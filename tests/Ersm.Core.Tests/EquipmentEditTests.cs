using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class EquipmentEditTests : EditorFixture
{
    private const int Slot = 2;
    private static int Start => Entry(Slot);
    private static int Summary => SaveLayout.Profile(Slot);

    private CharacterEditPreview Prepare(byte id = 0, byte gift = 0)
    {
        Save.SetNativeCharacter(Slot, "Aria", id, gift);
        return Reload();
    }

    private CharacterEditPreview Reload()
    {
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, Slot);
    }

    private static EquipmentPiece At(CharacterEditPreview preview, EquipmentSlot slot) =>
        Assert.Single(preview.Equipment.Pieces, p => p.Slot == slot);

    private CharacterEditPreview Export(CharacterEditPreview draft)
    {
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var copy = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        var result = copy.PreviewCharacterEdit(Hash(Destination), Slot);
        Assert.Equal(draft.Before, CurrentHash);
        Assert.Null(result.Equipment.Error);
        return result;
    }

    [Fact]
    public void EverySupportedArmorPairIsReversibleAndKeepsItsSlot()
    {
        using var stream = typeof(EquipmentCatalog).Assembly.GetManifestResourceStream("Ersm.Core.Equipment.txt")!;
        using var reader = new StreamReader(stream);
        int pairs = 0;
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('|');
            if (parts[1] is not ("Head" or "Chest") || parts[3].EndsWith(" (Altered)", StringComparison.Ordinal))
                continue;
            var item = EquipmentCatalog.Find(0x10000000u | uint.Parse(parts[0]))!;
            if (EquipmentCatalog.Alternate(item) is not { } variant) continue;
            Assert.Equal(item.Kind, variant.Kind);
            Assert.Equal(item, EquipmentCatalog.Alternate(variant));
            pairs++;
        }
        Assert.Equal(81, pairs);
    }

    [Fact]
    public void EveryNativeLoadoutResolvesOnlyOwnedEquipment()
    {
        foreach (var start in V260CreationOption.All)
        {
            var payload = V260NativeStart.Build(start, Slot, "Aria", Profile.SteamId, new byte[16]);
            var layout = CharacterLayout.Read(payload.Entry, Profile.SteamId, payload.Slot.Character, 260);
            var gear = EquipmentDraft.Read(payload.Entry, payload.Profile, layout);
            Assert.True(gear.Error == null, $"{start.ClassId} gift {start.Gift} {gear.Error}");
            Assert.Equal(6, gear.Pieces.Count(p => p.Kind == EquipmentKind.Hand));
            Assert.Equal(4, gear.Pieces.Count(p => p.Kind is EquipmentKind.Head or EquipmentKind.Chest or EquipmentKind.Arms or EquipmentKind.Legs));
            Assert.Equal(gear.Pieces.Count, gear.Pieces.Select(p => p.Handle).Distinct().Count());
            Assert.All(gear.Pieces, p => Assert.NotNull(p.Slot));
            Assert.Equal(0, gear.Changes);
        }
    }

    [Fact]
    public void CombinedEditsKeepHandlesAndProfilesInSyncWhenRefillTableGrows()
    {
        var preview = Prepare();
        var sword = At(preview, EquipmentSlot.Right1);
        var halberd = At(preview, EquipmentSlot.Right2);
        var armor = At(preview, EquipmentSlot.Chest);
        Assert.Equal(2000000u, sword.Id);
        Assert.Equal("Vagabond Knight Armor (Altered)", armor.Alternate);
        var draft = preview.WithWeaponUpgrade(sword.Handle, 25)
            .WithEquipped(sword.Handle, EquipmentSlot.Right2)
            .WithArmorVariant(armor.Handle).WithLevel(15).WithName("Ada")
            .WithItemQuantity(2900, true, 2).WithAddedRunes(123);
        Assert.Equal(3, draft.Equipment.Changes);
        Assert.False(preview.HasChanges);
        var result = Export(draft);
        Assert.Equal(draft.Proposed, result.Original);
        Assert.Equal(draft.ProposedStats, result.OriginalStats);
        Assert.Equal(draft.ProposedRunes, result.OriginalRunes);
        Assert.Equal(sword.Handle, At(result, EquipmentSlot.Right2).Handle);
        Assert.Equal(halberd.Handle, At(result, EquipmentSlot.Right1).Handle);
        Assert.Equal(25, result.Equipment.SavedPeak);
        Assert.Equal(preview.Layout.OwnerOffset + 8, result.Layout.OwnerOffset);
        var bytes = File.ReadAllBytes(Destination);
        uint Word(int offset) => ReadUInt32LittleEndian(bytes.AsSpan(offset));
        int player = Start + result.Layout.PlayerOffset;
        Assert.Equal(2000025u, Word(Start + sword.RecordOffset + 4));
        Assert.Equal((uint)sword.Index, Word(player + 0x280 + 12));
        Assert.Equal(2000025u, Word(player + 0x2F4 + 12));
        Assert.Equal(sword.Handle, Word(player + 0x34C + 12));
        Assert.Equal(0x80000000u | 2000025, Word(Summary + 0x17E + 12));
        Assert.Equal(2000025u, Word(Summary + 0x1D6 + 12));
        Assert.Equal(0x90000000u | 661100, Word(Summary + 0x17E + 13 * 4));
        Assert.Equal(661100u, Word(Summary + 0x1D6 + 13 * 4));
        Assert.Equal(0x10000000u | 661100, Word(Start + result.Layout.EquippedIdsOffset + 13 * 4));
        int history = Start + result.Layout.HistoryOffset;
        var ids = Enumerable.Range(1, (int)Word(history)).Select(i => Word(history + i * 8)).ToArray();
        Assert.Equal(ids.Distinct().Order(), ids);
        Assert.Contains(0x10000000u | 660100, ids);
        Assert.Contains(0x10000000u | 661100, ids);
        Assert.Contains(0x40000000u | 2900, ids);
        Assert.True(bytes.AsSpan(Entry(1), CharacterSize).SequenceEqual(Save.Bytes.AsSpan(Entry(1), CharacterSize)));
    }

    [Fact]
    public void DuplicateWeaponsSwapAsInstancesAndOnlyOneUpgrades()
    {
        var preview = Prepare(1, 3);
        var left = At(preview, EquipmentSlot.Left1);
        var right = At(preview, EquipmentSlot.Right1);
        Assert.Equal(left.Name, right.Name);
        Assert.NotEqual(left.Handle, right.Handle);
        var result = Export(preview.WithEquipped(left.Handle, EquipmentSlot.Right1).WithWeaponUpgrade(left.Handle, 7));
        Assert.Equal(right.Handle, At(result, EquipmentSlot.Left1).Handle);
        Assert.Equal(0, At(result, EquipmentSlot.Left1).Upgrade);
        Assert.Equal(left.Handle, At(result, EquipmentSlot.Right1).Handle);
        Assert.Equal(7, At(result, EquipmentSlot.Right1).Upgrade);
    }

    [Fact]
    public void RevertingGearProducesByteIdenticalExportAndKeepsOtherDrafts()
    {
        var preview = Prepare();
        var weapon = At(preview, EquipmentSlot.Right1);
        var armor = At(preview, EquipmentSlot.Chest);
        var draft = preview.WithEquipped(weapon.Handle, EquipmentSlot.Left1)
            .WithArmorVariant(armor.Handle).WithWeaponUpgrade(weapon.Handle, 25);
        Assert.Equal(25, draft.Equipment.Peak);
        var undo = draft.WithWeaponUpgrade(weapon.Handle, 0).WithArmorVariant(armor.Handle)
            .WithEquipped(weapon.Handle, EquipmentSlot.Right1);
        Assert.False(undo.HasChanges);
        Assert.Equal(0, undo.Equipment.Peak);
        Assert.Equal(1, draft.WithItemQuantity(830, false, 1).ResetEquipment().InventoryChanges);
        Assert.True(draft.WithName("Ada").ResetEquipment().NameChanged);
        Assert.False(draft.ResetEquipment().HasChanges);
        Export(undo);
        Assert.Equal(CurrentHash, Hash(Destination));
    }

    [Fact]
    public void RejectsIncompatibleItemsInvalidLevelsAndUnknownHandles()
    {
        var preview = Prepare(7);
        var bow = At(preview, EquipmentSlot.Left1);
        var arrow = At(preview, EquipmentSlot.Arrow1);
        var helm = At(preview, EquipmentSlot.Head);
        Assert.Throws<InvalidDataException>(() => preview.WithEquipped(arrow.Handle, EquipmentSlot.Bolt1));
        Assert.Throws<InvalidDataException>(() => preview.WithEquipped(bow.Handle, EquipmentSlot.Head));
        Assert.Throws<InvalidDataException>(() => preview.WithEquipped(helm.Handle, EquipmentSlot.Chest));
        Assert.Throws<InvalidDataException>(() => preview.WithEquipped(bow.Handle, (EquipmentSlot)16));
        Assert.Throws<InvalidDataException>(() => preview.WithWeaponUpgrade(bow.Handle, 26));
        Assert.Throws<InvalidDataException>(() => preview.WithWeaponUpgrade(bow.Handle, -1));
        Assert.Throws<InvalidDataException>(() => preview.WithWeaponUpgrade(arrow.Handle, 1));
        Assert.Throws<InvalidDataException>(() => preview.WithWeaponUpgrade(helm.Handle, 1));
        Assert.Throws<InvalidDataException>(() => preview.WithWeaponUpgrade(0x8000FFFF, 1));
        Assert.Throws<InvalidDataException>(() => preview.WithArmorVariant(bow.Handle));
        var result = Export(preview.WithEquipped(arrow.Handle, EquipmentSlot.Arrow2));
        Assert.Equal(arrow.Handle, At(result, EquipmentSlot.Arrow2).Handle);
    }

    // Give the synthetic character a spare instance, reusing an unowned
    // record of the same size. No production allocator or save sample needed.
    private uint AddFixtureItem(CharacterLayout layout, uint id, bool stored, bool attached = false)
    {
        bool armor = id >> 28 == 1;
        int pos = 0x30;
        var owned = Enumerable.Range(0, 16).Select(i => Word(layout.PlayerOffset + 0x34C + 4 * i)).ToHashSet();
        while (pos < layout.PlayerOffset)
        {
            uint handle = Word(pos);
            if (!owned.Contains(handle) && handle >> 28 == (armor ? 9 : 8)
                && (armor || attached == (Word(pos + 16) != 0)))
            {
                Put(pos + 4, id);
                int bag = stored ? layout.StorageOffset : layout.PlayerOffset + 0x3A4;
                Put(bag, Word(bag) + 1);
                int item = bag + 4 + 48 * 12;
                Put(item, handle);
                Put(item + 4, 1);
                Put(item + 8, 777);
                return handle;
            }
            pos += (handle >> 28) switch { 8 => 21, 9 => 16, _ => 8 };
        }
        throw new InvalidOperationException("Missing fixture record.");
    }

    private uint Word(int offset) => ReadUInt32LittleEndian(Save.Bytes.AsSpan(Start + offset));
    private void Put(int offset, uint value) => WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + offset), value);

    [Fact]
    public void StoredLegendaryWeaponIsSkippedAndUpgradingAloneDoesNotGrantProgress()
    {
        uint handle = AddFixtureItem(Prepare().Layout, 2140003, true);
        var draft = Reload().WithWeaponUpgrade(handle, 8);
        Assert.Equal(0, draft.Equipment.LegendaryCount);
        Assert.Equal(8, draft.Equipment.MissingLegendaryArmaments.Count);
        var completed = draft.WithMissingLegendaryArmaments();
        Assert.Equal(8, completed.Equipment.LegendaryCount);
        var sword = Assert.Single(completed.Equipment.Pieces, p => p.Id / 10000 == 214);
        Assert.True(sword.Stored);
        Assert.Equal(2140008u, sword.Id);
    }

    [Fact]
    public void StoredSomberGearHonorsCapAndExistingPeakAndCannotEquip()
    {
        var layout = Prepare().Layout;
        uint knife = AddFixtureItem(layout, 1010000, true);
        var preview = Reload();
        Assert.Null(preview.Equipment.Error);
        Assert.Empty(preview.Equipment.CompatibleSlots(knife));
        Assert.Throws<InvalidDataException>(() => preview.WithEquipped(knife, EquipmentSlot.Left1));
        Assert.Throws<InvalidDataException>(() => preview.WithWeaponUpgrade(knife, 11));
        Assert.Equal(12, preview.WithWeaponUpgrade(knife, 5).Equipment.Peak);
        Assert.Equal(25, preview.WithWeaponUpgrade(knife, 10).Equipment.Peak);
        Save.Bytes[Start + layout.PlayerOffset + 0xDA] = 19;
        preview = Reload();
        var result = Export(preview.WithWeaponUpgrade(knife, 5));
        Assert.Equal(19, result.Equipment.SavedPeak);
        Assert.Equal("Black Knife +5", result.Equipment.Pieces.Single(p => p.Handle == knife).Name);
        Assert.True(Save.Bytes.AsSpan(GlobalOffset, GlobalSize)
            .SequenceEqual(File.ReadAllBytes(Destination).AsSpan(GlobalOffset, GlobalSize)));
    }

    [Fact]
    public void EquippingSpareArmorReturnsOriginalToCarriedInventory()
    {
        var layout = Prepare().Layout;
        uint head = AddFixtureItem(layout, 0x10000000 | 630000, false);
        var preview = Reload();
        var old = At(preview, EquipmentSlot.Head);
        var draft = preview.WithEquipped(head, EquipmentSlot.Head);
        Assert.Equal(2, draft.Equipment.Changes);
        var result = Export(draft);
        Assert.Equal(head, At(result, EquipmentSlot.Head).Handle);
        Assert.Equal("Carried", result.Equipment.Pieces.Single(p => p.Handle == old.Handle).Location);
        Assert.Equal(old.Index, result.Equipment.Pieces.Single(p => p.Handle == old.Handle).Index);
    }

    [Fact]
    public void UpgradePreservesAffinityAndExistingAttachment()
    {
        var layout = Prepare().Layout;
        uint blade = AddFixtureItem(layout, 2000103, false, true);
        var preview = Reload();
        Assert.Null(preview.Equipment.Error);
        var result = Export(preview.WithEquipped(blade, EquipmentSlot.Right1).WithWeaponUpgrade(blade, 13));
        var equipped = At(result, EquipmentSlot.Right1);
        Assert.Equal(2000113u, equipped.Id);
        int pos = Start + equipped.RecordOffset;
        Assert.True(Save.Bytes.AsSpan(pos + 8, 13).SequenceEqual(File.ReadAllBytes(Destination).AsSpan(pos + 8, 13)));
    }

    [Fact]
    public void TalismanReorderPreservesEffectsAndUsesUnlockedSlotsOnly()
    {
        var initial = Prepare(0, 1);
        var talisman = At(initial, EquipmentSlot.Talisman1);
        Assert.Throws<InvalidDataException>(() => initial.WithEquipped(talisman.Handle, EquipmentSlot.Talisman2));
        Save.Bytes[Start + initial.Layout.PlayerOffset + 0xBE] = 1;
        var preview = Reload();
        var result = Export(preview.WithEquipped(talisman.Handle, EquipmentSlot.Talisman2));
        Assert.Equal(preview.OriginalStats, result.OriginalStats);
        Assert.Equal(talisman.Handle, At(result, EquipmentSlot.Talisman2).Handle);
        Assert.DoesNotContain(result.Equipment.Pieces, p => p.Slot == EquipmentSlot.Talisman1);
    }

    [Fact]
    public void BadLinksChecksumsAndProfileCopiesDisableOnlyGear()
    {
        var preview = Prepare();
        var sword = At(preview, EquipmentSlot.Right1);
        int player = preview.Layout.PlayerOffset;
        foreach (int offset in new[]
        {
            Start + player + 0x284, Start + player + 0x350, Start + preview.Layout.EquippedIdsOffset + 4,
            Start + preview.Layout.PlayerChecksumsOffset + 28, Start + preview.Layout.PlayerChecksumsOffset + 32,
            Start + sword.RecordOffset + 4, Summary + 0x17E + 4, Summary + 0x1D6 + 4
        })
        {
            Save.Bytes[offset] ^= 1;
            var bad = Reload();
            Assert.NotNull(bad.Equipment.Error);
            Assert.Empty(bad.Equipment.Pieces);
            Assert.True(bad.WithName("Ada").NameChanged);
            Assert.Throws<InvalidDataException>(() => bad.WithWeaponUpgrade(sword.Handle, 1));
            Save.Bytes[offset] ^= 1;
        }
    }
}
