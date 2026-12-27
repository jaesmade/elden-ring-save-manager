using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class InventoryEditTests : EditorFixture
{
    private const int Slot = 2, Prawn = 830, Rune = 2900, Branch = 3350, Fruit = 20720;
    private static int Start => Entry(Slot);

    private CharacterEditPreview Prepare()
    {
        // This Vagabond starts with five Boiled Prawns on the quick bar and
        // refill settings for both Prawns and (as yet unowned) Branches.
        var option = V260CreationOption.All.First(t => t.ClassId == 0 && t.Gift == 8);
        var payload = V260NativeStart.Build(option, Slot, "Aria", Profile.SteamId, new byte[16]);
        Save.Bytes[Flag(Slot)] = 1;
        payload.Entry.CopyTo(Save.Bytes, Start);
        payload.Profile.CopyTo(Save.Bytes, SaveLayout.Profile(Slot));
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, Slot);
    }

    private static InventoryStack Stack(CharacterEditPreview preview, int id, bool stored = false) =>
        Assert.Single(preview.Inventory, s => s.Item.Id == id && s.Stored == stored);

    private static uint Word(byte[] bytes, int offset) => ReadUInt32LittleEndian(bytes.AsSpan(Start + offset));

    private static uint[] History(byte[] bytes, CharacterLayout layout)
    {
        int offset = layout.HistoryOffset;
        long count = ReadInt64LittleEndian(bytes.AsSpan(Start + offset));
        Assert.InRange(count, 0, 14000);
        return Enumerable.Range(1, (int)count).Select(i => Word(bytes, offset + 8 * i)).ToArray();
    }

    [Fact]
    public void EquippedQuantityChangesOnlyItsWordAndSlotChecksum()
    {
        var preview = Prepare();
        var stack = Stack(preview, Prawn);
        Assert.Equal(5, stack.OriginalQuantity);
        Assert.Equal(99, stack.Limit);
        Assert.False(stack.CanRemove);
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Prawn, false, 0));
        var draft = preview.WithItemQuantity(Prawn, false, 99);
        Assert.Equal(1, draft.InventoryChanges);
        Assert.True(draft.HasChanges);
        Assert.Equal(5, Stack(preview, Prawn).Quantity);
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);

        // The gift is the thirteenth carried item. Include every other slot,
        // the quick item references, player checksums and profile in this check.
        int gift = preview.Layout.PlayerOffset + 0x3A8 + 12 * 12;
        Assert.Equal(0xB000033Eu, Word(Save.Bytes, gift));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + gift + 4), 99);
        MD5.HashData(Save.Bytes.AsSpan(Start + 16, CharacterSize - 16), Save.Bytes.AsSpan(Start, 16));
        Assert.True(Save.Bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Destination)));
        Assert.Equal(preview.Before, CurrentHash);
    }

    [Fact]
    public void NewStacksShareHistoryAndRefillSettingsAcrossLocationsAndComposeWithCharacterEdits()
    {
        var preview = Prepare();
        int refill = preview.Layout.PlayerOffset + 0x94CC;
        // Turn off auto-refill for the Branch before acquisition.
        Assert.Equal(7u, Word(Save.Bytes, refill));
        Assert.Equal(0x40000D16u, Word(Save.Bytes, refill + 52));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + refill + 56), 0);
        Save.Write(Profile.FilePath);
        preview = Editor.PreviewCharacterEdit(CurrentHash, Slot);
        var draft = preview.WithItemQuantity(Rune, true, 600).WithAddedRunes(123)
            .WithItemQuantity(Branch, false, 7).WithName("Edited")
            .WithItemQuantity(Rune, false, 13)
            .WithAttributes(preview.OriginalStats!.Attributes with { Vigor = 20 })
            .WithItemQuantity(Fruit, true, 999);
        Assert.Equal(4, draft.InventoryChanges);
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var copy = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        var result = copy.PreviewCharacterEdit(Hash(Destination), Slot);
        Assert.Equal(draft.Proposed, result.Original);
        Assert.Equal(draft.ProposedStats, result.OriginalStats);
        Assert.Equal(draft.ProposedRunes, result.OriginalRunes);
        Assert.Equal(13, Stack(result, Rune).Quantity);
        Assert.Equal(600, Stack(result, Rune, true).Quantity);
        Assert.Equal(999, Stack(result, Fruit, true).Quantity);
        Assert.Equal(7, Stack(result, Branch).Quantity);
        Assert.Equal(5, Stack(result, Prawn).Quantity);
        Assert.False(result.HasChanges);

        byte[] bytes = File.ReadAllBytes(Destination);
        int held = result.Layout.PlayerOffset + 0x3A4;
        Assert.Equal(15u, Word(bytes, held));
        Assert.Equal(2u, Word(bytes, result.Layout.StorageOffset));
        // New orders follow the Prawn's 627 across both bags.
        int stored = result.Layout.StorageOffset;
        var orders = new[] { held + 12 * 14, held + 12 * 15, stored + 12, stored + 24 }
            .Select(i => Word(bytes, i)).Order().ToArray();
        Assert.Equal(new uint[] { 628, 629, 630, 631 }, orders);
        Assert.Equal(preview.Layout.StorageOffset + 16, result.Layout.StorageOffset);
        Assert.Equal(preview.Layout.OwnerOffset + 16, result.Layout.OwnerOffset);
        Assert.Equal(9u, Word(bytes, refill));
        Assert.True(Save.Bytes.AsSpan(Start + refill + 4, 56).SequenceEqual(bytes.AsSpan(Start + refill + 4, 56)));
        var appended = new[] { refill + 60, refill + 68 }.ToDictionary(i => Word(bytes, i), i => Word(bytes, i + 4));
        Assert.Equal(0u, appended[0x40000000u | Rune]);
        Assert.Equal(1u, appended[0x40000000u | Fruit]);
        var expected = History(Save.Bytes, preview.Layout)
            .Concat(new uint[] { 0x40000000u | Rune, 0x40000000u | Fruit, 0x40000000u | Branch }).Order();
        Assert.Equal(expected, History(bytes, result.Layout));
    }

    [Fact]
    public void RemovingAndReacquiringKeepsOtherStacksAndAcquisitionData()
    {
        var initial = Prepare();
        var editor = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        CharacterEditPreview Apply(CharacterEditPreview proposal)
        {
            editor.WriteCharacterEdit(proposal, null, true, Closed);
            return editor.PreviewCharacterEdit(CurrentHash, Slot);
        }
        var added = Apply(initial.WithItemQuantity(Rune, false, 1).WithItemQuantity(Rune, true, 2)
            .WithItemQuantity(Fruit, false, 3));
        var removal = added.WithItemQuantity(Rune, false, 0).WithItemQuantity(Rune, true, 0);
        Assert.Equal(2, removal.InventoryChanges);
        Assert.Equal(0, Stack(removal, Rune).Quantity);
        Assert.False(removal.WithItemQuantity(Rune, true, 2).WithItemQuantity(Rune, false, 1).HasChanges);
        byte[] before = File.ReadAllBytes(Profile.FilePath);
        var removed = Apply(removal);
        Assert.DoesNotContain(removed.Inventory, s => s.Item.Id == Rune);
        Assert.Contains(removed.AvailableItems, s => s.Item.Id == Rune && s.Stored);
        Assert.Equal(3, Stack(removed, Fruit).Quantity);
        byte[] after = File.ReadAllBytes(Profile.FilePath);
        Assert.Equal(14u, Word(after, removed.Layout.PlayerOffset + 0x3A4));
        Assert.Equal(0u, Word(after, removed.Layout.StorageOffset));
        Assert.Equal(added.Layout, removed.Layout);
        int refill = Start + added.Layout.RefillOffset;
        int length = Start + added.Layout.EquippedIdsOffset - refill;
        Assert.True(before.AsSpan(refill, length).SequenceEqual(after.AsSpan(refill, length)));
        Assert.Equal(History(before, added.Layout), History(after, removed.Layout));
        var reacquired = Apply(removed.WithItemQuantity(Rune, true, 22));
        Assert.Equal(22, Stack(reacquired, Rune, true).Quantity);
        Assert.Equal(added.Layout, reacquired.Layout);
        Assert.Equal(History(before, added.Layout), History(File.ReadAllBytes(Profile.FilePath), reacquired.Layout));
    }

    [Fact]
    public void RejectsUnknownOrRestrictedGoodsAndOverflowsAndUndoIsByteIdentical()
    {
        var preview = Prepare();
        foreach (int id in new[] { -1, 0, 1001, 8000, 9500, 10010, 0x4000033E, int.MaxValue })
            Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(id, false, 1));
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Prawn, false, -1));
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Prawn, false, 100));
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Rune, true, 601));
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Branch, false, 11));
        var undo = preview.WithItemQuantity(Rune, true, 1).WithItemQuantity(Prawn, false, 2)
            .WithItemQuantity(Prawn, false, 5).WithItemQuantity(Rune, true, 0);
        Assert.Equal(0, undo.InventoryChanges);
        Assert.False(undo.HasChanges);
        Editor.WriteCharacterEdit(undo, Destination, true, Closed);
        Assert.Equal(CurrentHash, Hash(Destination));
    }

    [Fact]
    public void WholeCatalogueRoundTripsWithUnchangedWorldAndUnusedTail()
    {
        Assert.Equal(201, InventoryCatalog.Items.Count);
        Assert.Equal(201, InventoryCatalog.Items.Select(s => s.Id).Distinct().Count());
        var preview = Prepare();
        var before = preview.Layout;
        // Leave a marker in stale buffer space outside the area used by the new records.
        Save.Bytes[Start + CharacterSize - 1] = 0xCE;
        Save.Write(Profile.FilePath);
        preview = Editor.PreviewCharacterEdit(CurrentHash, Slot);
        Assert.Equal(401, preview.AvailableItems.Count);
        var draft = preview;
        foreach (var item in InventoryCatalog.Items)
            draft = draft.WithItemQuantity(item.Id, false, item.MaxHeld).WithItemQuantity(item.Id, true, item.MaxStored);
        Assert.Equal(402, draft.InventoryChanges);
        Assert.Empty(draft.AvailableItems);
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var editor = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        var result = editor.PreviewCharacterEdit(Hash(Destination), Slot);
        Assert.Null(result.InventoryError);
        Assert.Equal(402, result.Inventory.Count);
        Assert.All(result.Inventory, stack => Assert.Equal(stack.Limit, stack.Quantity));
        byte[] bytes = File.ReadAllBytes(Destination);
        int growth = result.Layout.OwnerOffset - before.OwnerOffset;
        Assert.Equal((201 - 2) * 8, growth);
        Assert.True(Save.Bytes.AsSpan(Start + before.EquippedIdsOffset, before.StorageOffset - before.EquippedIdsOffset)
            .SequenceEqual(bytes.AsSpan(Start + result.Layout.EquippedIdsOffset, before.StorageOffset - before.EquippedIdsOffset)));
        int world = before.HistoryOffset + V260StartingHistory.HistorySize;
        Assert.True(Save.Bytes.AsSpan(Start + world, before.DataEnd - world)
            .SequenceEqual(bytes.AsSpan(Start + world + growth, before.DataEnd - world)));
        Assert.Equal(0xCE, bytes[Start + CharacterSize - 1]);
        Assert.Equal(CurrentHash, preview.Before);
    }

    [Fact]
    public void FullStorageReusesOnlyTheRemovedRecordEvenAtTheLastIndex()
    {
        var preview = Prepare();
        int storage = preview.Layout.StorageOffset;
        const int capacity = 0x780;
        Put(storage, capacity);
        for (int i = 0; i < capacity; i++)
        {
            int offset = storage + 4 + i * 12;
            Put(offset, 0xB0100000u + (uint)i); // Unrecognized goods must be left alone.
            Put(offset + 4, 1);
            Put(offset + 8, (uint)i + 1);
        }
        int last = storage + 4 + (capacity - 1) * 12;
        Put(last, 0xB0000000 | Prawn);
        Put(storage + 0x6008, 2047);
        Put(storage + 0x600C, 4000);
        var full = Reload();
        Assert.Throws<InvalidDataException>(() => full.WithItemQuantity(Branch, true, 1));
        var replacement = full.WithItemQuantity(Prawn, true, 0).WithItemQuantity(Branch, true, 2);
        Assert.Throws<InvalidDataException>(() => replacement.WithItemQuantity(Prawn, true, 1));
        Editor.WriteCharacterEdit(replacement, Destination, true, Closed);
        var bytes = File.ReadAllBytes(Destination);
        Assert.True(Save.Bytes.AsSpan(Start + storage, last - storage).SequenceEqual(bytes.AsSpan(Start + storage, last - storage)));
        Assert.Equal(0xB0000000u | Branch, Word(bytes, last));
        Assert.Equal(4001u, Word(bytes, last + 8));
        Assert.Equal(2047u, Word(bytes, storage + 0x6008));
    }

    [Fact]
    public void DuplicateOrMisplacedGoodsCannotBeEditedOrAddedAgain()
    {
        var layout = Prepare().Layout;
        int key = layout.PlayerOffset + V260Inventory.KeyCount;
        Put(key, 2);
        Put(key + 4, 0xB0000000 | Prawn);
        Put(key + 8, 4);
        Put(key + 16, 0xB0000000 | Rune);
        Put(key + 20, 1);
        var preview = Reload();
        Assert.Null(preview.InventoryError);
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Prawn, false, 1));
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Rune, false, 1));
        Assert.Equal(1, preview.WithItemQuantity(Rune, true, 1).InventoryChanges);
    }

    [Fact]
    public void DanglingPouchIndexIsNotReusedAndSingleLinkPreventsRemoval()
    {
        var preview = Prepare();
        int player = preview.Layout.PlayerOffset;
        Put(player + 0x9488, 0x18D); // Unoccupied carried slot index 13.
        Put(player + 0x9428, uint.MaxValue);
        Put(player + 0x942C, uint.MaxValue); // The equipped ID copy alone must protect the Prawn.
        var linked = Reload();
        Assert.Throws<InvalidDataException>(() => linked.WithItemQuantity(Prawn, false, 0));
        Editor.WriteCharacterEdit(linked.WithItemQuantity(Branch, false, 1), Destination, true, Closed);
        byte[] bytes = File.ReadAllBytes(Destination);
        int entries = player + V260Inventory.InventoryEntries;
        Assert.Equal(0u, Word(bytes, entries + 13 * 12));
        Assert.Equal(0xB0000000u | Branch, Word(bytes, entries + 14 * 12));
    }

    [Fact]
    public void CannotOverflowAcquisitionOrderOrHistory()
    {
        var layout = Prepare().Layout;
        Put(layout.StorageOffset + 0x600C, uint.MaxValue);
        var preview = Reload();
        Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Rune, false, 1));
        Assert.Equal(1, preview.WithItemQuantity(Prawn, false, 1).InventoryChanges);
        Put(layout.StorageOffset + 0x600C, 1);
        Put(layout.HistoryOffset, 14000);
        for (uint i = 1; i <= 14000; i++)
        {
            Put(layout.HistoryOffset + 8 * (int)i, i);
            Put(layout.HistoryOffset + 8 * (int)i + 4, 1);
        }
        var full = Reload();
        Assert.Null(full.InventoryError);
        Assert.Throws<InvalidDataException>(() => full.WithItemQuantity(Rune, true, 1));
    }

    [Fact]
    public void UnsupportedInventoryBlocksOnlyItemEditing()
    {
        var layout = Prepare().Layout;
        Put(layout.StorageOffset, 1); // Claims an occupied record in an empty chest.
        AssertDisabled();
        Put(layout.StorageOffset, 0);
        Put(layout.RefillOffset + 8, 2);
        AssertDisabled();
        Put(layout.RefillOffset + 8, 1);
        Put(layout.HistoryOffset, 14001);
        AssertDisabled();

        void AssertDisabled()
        {
            var preview = Reload();
            Assert.NotNull(preview.InventoryError);
            Assert.Empty(preview.Inventory);
            Assert.Throws<InvalidDataException>(() => preview.WithItemQuantity(Prawn, false, 1));
            Assert.True(preview.WithName("Aria II").NameChanged);
        }
    }

    private void Put(int offset, uint value) => WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + offset), value);

    private CharacterEditPreview Reload()
    {
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, Slot);
    }
}
