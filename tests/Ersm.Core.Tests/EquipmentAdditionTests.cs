using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class EquipmentAdditionTests : EditorFixture
{
    private const int Slot = 2;
    private static int Start => Entry(Slot);
    private const uint Katana = 9000000, Moonveil = 9060000, Helm = 0x10000000 | 60000;
    private const uint Unsheathe = 11400, BloodySlash = 20400;
    private static readonly uint[] LegendaryIds =
        [2140000, 3090000, 3150000, 3170000, 4080000, 4100000, 7100000, 12200000, 16090000];

    private CharacterEditPreview Prepare()
    {
        Save.SetNativeCharacter(Slot, "Aria", 0, 8);
        return Reload();
    }

    private CharacterEditPreview Reload()
    {
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, Slot);
    }

    private CharacterEditPreview Export(CharacterEditPreview draft)
    {
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var copy = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        var result = copy.PreviewCharacterEdit(Hash(Destination), Slot);
        Assert.Equal(draft.Before, CurrentHash);
        Assert.Null(result.Equipment.Error);
        Assert.Null(result.InventoryError);
        return result;
    }

    private uint Word(int pos) => ReadUInt32LittleEndian(Save.Bytes.AsSpan(Start + pos));
    private void Put(int pos, uint value) => WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + pos), value);

    [Fact]
    public void EachLegendaryWeaponSetsOnlyItsOwnAcquisitionBitEvenAtMaxUpgrade()
    {
        var layout = Prepare().Layout;
        Save.Bytes.AsSpan(Start + layout.OwnerOffset + 0x28, 4).Clear();
        var original = Reload();
        Assert.Equal(LegendaryIds, original.Equipment.MissingLegendaryArmaments.Select(i => i.Id).Order());
        Assert.Equal(0, original.Equipment.SavedLegendaryCount);
        for (int bit = 0; bit < LegendaryIds.Length; bit++)
        {
            var draft = original.WithNewEquipment(LegendaryIds[bit]);
            var weapon = draft.Equipment.Pieces.Last();
            Assert.Equal(10, weapon.MaxUpgrade);
            Assert.Empty(draft.Equipment.CompatibleSkills(weapon.Handle));
            var gear = draft.WithWeaponUpgrade(weapon.Handle, 10).Equipment;
            Assert.Equal(1, gear.LegendaryCount);
            var entry = Save.Bytes.AsSpan(Start, CharacterSize).ToArray();
            var profile = Save.Bytes.AsSpan(SaveLayout.Profile(Slot), ProfileSize).ToArray();
            gear.Write(entry, profile, layout, Slot, []);
            Assert.Equal(1u << bit, ReadUInt32LittleEndian(entry.AsSpan(layout.HistoryOffset - 0x30)));
        }
    }

    [Fact]
    public void AddMissingPreservesTrophyNeighborsAndHistoryAcrossGearAndRefillGrowth()
    {
        int trophies = Prepare().Layout.HistoryOffset - 0x34;
        // One previously acquired but no longer owned weapon, and unrelated progress.
        Save.Bytes.AsSpan(Start + trophies + 4, 48).Fill(0xA6);
        Put(trophies + 4, 0xA6A6FE02);
        var original = Reload();
        Assert.Equal(1, original.Equipment.SavedLegendaryCount);
        Assert.Equal(9, original.Equipment.MissingLegendaryArmaments.Count);
        var draft = original.WithItemQuantity(2900, false, 2).WithNewEquipment(16090000);
        var bolt = draft.Equipment.Pieces.Last();
        draft = draft.WithWeaponUpgrade(bolt.Handle, 10).WithEquipped(bolt.Handle, EquipmentSlot.Right1);
        Assert.Equal(8, draft.Equipment.MissingLegendaryArmaments.Count);
        Assert.Equal(2, draft.Equipment.LegendaryCount);
        draft = draft.WithMissingLegendaryArmaments();
        Assert.Same(draft, draft.WithMissingLegendaryArmaments());
        Assert.Equal(9, draft.Equipment.LegendaryCount);
        Assert.Equal(1, draft.ResetEquipment().Equipment.LegendaryCount);
        var result = Export(draft);
        Assert.Equal(9, result.Equipment.SavedLegendaryCount);
        Assert.Empty(result.Equipment.MissingLegendaryArmaments);
        Assert.Equal(16090010u, result.Equipment.Pieces.Single(p => p.Slot == EquipmentSlot.Right1).Id);
        Assert.Equal(original.Equipment.Pieces.Count + 9, result.Equipment.Pieces.Count);
        Assert.Equal(9 * 13 + 8, result.Layout.HistoryOffset - original.Layout.HistoryOffset);
        var bytes = File.ReadAllBytes(Destination);
        var expected = Save.Bytes.AsSpan(Start + trophies, 0x34).ToArray();
        expected[4] = expected[5] = 0xFF;
        int history = Start + result.Layout.HistoryOffset;
        Assert.Equal(expected, bytes.AsSpan(history - 0x34, 0x34).ToArray());
        var ids = Enumerable.Range(1, ReadInt32LittleEndian(bytes.AsSpan(history)))
            .Select(i => ReadUInt32LittleEndian(bytes.AsSpan(history + i * 8))).ToArray();
        foreach (uint id in LegendaryIds) Assert.Single(ids, value => value == id);
        var duplicate = result.WithNewEquipment(3090000);
        Assert.Equal(9, duplicate.Equipment.LegendaryCount);
        Assert.Equal(2, duplicate.Equipment.Pieces.Count(p => p.Id == 3090000));
    }

    [Fact]
    public void GearAndRefillGrowthPreserveOriginalRecordsWorldAndOtherCharacters()
    {
        var original = Prepare();
        var draft = original.WithItemQuantity(2900, false, 4).WithNewEquipment(Katana);
        var blade = draft.Equipment.Pieces.Last();
        draft = draft.WithWeaponUpgrade(blade.Handle, 15).WithAshOfWar(blade.Handle, Unsheathe, "Keen")
            .WithEquipped(blade.Handle, EquipmentSlot.Right1).WithNewEquipment(Helm);
        var head = draft.Equipment.Pieces.Last();
        draft = draft.WithArmorVariant(head.Handle).WithEquipped(head.Handle, EquipmentSlot.Head)
            .WithNewEquipment(Katana).WithName("New").WithLevel(25).WithAddedRunes(123);
        var result = Export(draft);
        Assert.Equal(draft.Proposed, result.Original);
        Assert.Equal(draft.ProposedRunes, result.OriginalRunes);
        Assert.Equal(draft.ProposedStats, result.OriginalStats);
        Assert.Equal(34, result.Layout.PlayerOffset - original.Layout.PlayerOffset);
        Assert.Equal(42, result.Layout.DataEnd - original.Layout.DataEnd);
        var gear = result.Equipment.Pieces;
        Assert.Equal(2, gear.Count(p => p.Id / 10000 == Katana / 10000));
        Assert.Equal(gear.Count, gear.Select(p => p.Index).Distinct().Count());
        var weapon = gear.Single(p => p.Slot == EquipmentSlot.Right1);
        Assert.Equal(9000215u, weapon.Id);
        Assert.Equal(Unsheathe, weapon.AshId);
        Assert.Equal("Keen", weapon.Affinity);
        Assert.Equal(61000u, gear.Single(p => p.Slot == EquipmentSlot.Head).Id);
        Assert.Equal(4, result.Inventory.Single(s => s.Item.Id == 2900).Quantity);
        Assert.False(result.HasChanges);
        byte[] bytes = File.ReadAllBytes(Destination);
        uint Read(int offset) => ReadUInt32LittleEndian(bytes.AsSpan(Start + offset));
        Assert.Equal(weapon.GemHandle, Read(0x30));
        Assert.Equal(0x80000000u | Unsheathe, Read(0x34));
        Assert.Equal(weapon.GemHandle, Read(weapon.RecordOffset + 16));
        Assert.Equal(weapon.Handle, Read(result.Layout.PlayerOffset + 0x3A8 + (weapon.Index - 0x180) * 12));
        Assert.Equal(17u, Read(result.Layout.PlayerOffset + 0x3A4));
        int history = result.Layout.HistoryOffset;
        var ids = Enumerable.Range(1, (int)Read(history)).Select(i => Read(history + i * 8)).ToArray();
        Assert.Equal(ids.Distinct().Order(), ids);
        Assert.Contains(Katana, ids);
        Assert.Contains(0x10000000u | 61000, ids);
        Assert.Contains(0x80000000u | Unsheathe, ids);
        Assert.DoesNotContain(weapon.Id, ids);
        foreach (var piece in original.Equipment.Pieces)
        {
            var moved = gear.Single(p => p.Handle == piece.Handle);
            int size = piece.Kind == EquipmentKind.Hand ? 21 : 16;
            Assert.True(Save.Bytes.AsSpan(Start + piece.RecordOffset, size)
                .SequenceEqual(bytes.AsSpan(Start + moved.RecordOffset, size)));
        }
        int world = original.Layout.HistoryOffset + V260StartingHistory.HistorySize;
        Assert.True(Save.Bytes.AsSpan(Start + world, original.Layout.OwnerOffset - world)
            .SequenceEqual(bytes.AsSpan(Start + world + 42, original.Layout.OwnerOffset - world)));
        Assert.True(Save.Bytes.AsSpan(Entry(1), CharacterSize).SequenceEqual(bytes.AsSpan(Entry(1), CharacterSize)));
    }

    [Fact]
    public void ReplacingAndClearingReturnsThePreviousAshAndPreservesLevel()
    {
        var initial = Prepare();
        var editor = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        CharacterEditPreview Apply(CharacterEditPreview draft)
        {
            editor.WriteCharacterEdit(draft, null, true, Closed);
            File.ReadAllBytes(Profile.FilePath).CopyTo(Save.Bytes, 0);
            return editor.PreviewCharacterEdit(CurrentHash, Slot);
        }
        var weapon = initial.Equipment.Pieces.Single(p => p.Slot == EquipmentSlot.Right1);
        uint handle = weapon.Handle;
        var infused = Apply(initial.WithWeaponUpgrade(handle, 14).WithAshOfWar(handle, BloodySlash, "Blood"));
        var first = infused.Equipment.Pieces.Single(p => p.Handle == handle);
        Assert.Equal(2001114u, first.Id);
        Assert.NotEqual(0u, first.GemHandle);
        Assert.Equal(initial.Layout, infused.Layout);
        int held = infused.Layout.PlayerOffset + 0x3A4;
        uint count = Word(held);
        var changed = Apply(infused.WithAshOfWar(handle, BloodySlash, "Occult"));
        Assert.Equal(first.GemHandle, changed.Equipment.Pieces.Single(p => p.Handle == handle).GemHandle);
        Assert.Equal(count, Word(held));
        var replaced = Apply(changed.WithAshOfWar(handle, 22700, "Cold"));
        var second = replaced.Equipment.Pieces.Single(p => p.Handle == handle);
        Assert.NotEqual(first.GemHandle, second.GemHandle);
        Assert.Equal(count + 1, Word(held));
        Assert.Equal(first.GemHandle, Word(held + 4 + (int)count * 12));
        var cleared = Apply(replaced.WithAshOfWar(handle, 0, "Standard"));
        var last = cleared.Equipment.Pieces.Single(p => p.Handle == handle);
        Assert.Equal(0u, last.GemHandle);
        Assert.Equal(2000014u, last.Id);
        Assert.Equal(count + 2, Word(held));
        Assert.Equal(second.GemHandle, Word(held + 4 + ((int)count + 1) * 12));
        Assert.Equal(14, cleared.Equipment.SavedPeak);
    }

    [Fact]
    public void RejectsWrongWeaponAffinityAndUnknownOrUnavailableEquipment()
    {
        var draft = Prepare().WithNewEquipment(Katana).WithNewEquipment(Moonveil);
        var katana = draft.Equipment.Pieces.Single(p => p.Id == Katana);
        var moonveil = draft.Equipment.Pieces.Single(p => p.Id == Moonveil);
        var sword = draft.Equipment.Pieces.Single(p => p.Slot == EquipmentSlot.Right1);
        Assert.Empty(draft.Equipment.CompatibleSkills(moonveil.Handle));
        Assert.Throws<InvalidDataException>(() => draft.WithAshOfWar(moonveil.Handle, Unsheathe, "Keen"));
        Assert.Throws<InvalidDataException>(() => draft.WithAshOfWar(sword.Handle, Unsheathe, "Keen"));
        Assert.Throws<InvalidDataException>(() => draft.WithAshOfWar(katana.Handle, BloodySlash, "Cold"));
        Assert.Throws<InvalidDataException>(() => draft.WithAshOfWar(katana.Handle, 0, "Heavy"));
        Assert.Throws<InvalidDataException>(() => draft.WithAshOfWar(katana.Handle, 999999, "Standard"));
        foreach (uint id in new uint[] { 110000, 9000001, 50000000, 0x10000000 | 10000, 0x20000000 | 6100 })
            Assert.Throws<InvalidDataException>(() => draft.WithNewEquipment(id));
        Save.Bytes.AsSpan(Start + draft.Layout.OwnerOffset + 0x28, 4).Clear();
        var noDlc = Reload();
        Assert.DoesNotContain(noDlc.Equipment.Catalog, item => item.Content != "Base game");
        Assert.Throws<InvalidDataException>(() => noDlc.WithNewEquipment(62500000));
        Assert.Throws<InvalidDataException>(() => noDlc.WithNewEquipment(67530000));
        Assert.NotEmpty(noDlc.Equipment.Catalog);
    }

    [Fact]
    public void ResetRestoresOriginalBytesAndDropsPendingAshesAndGear()
    {
        var source = Prepare();
        var item = source.Equipment.Pieces.Single(p => p.Slot == EquipmentSlot.Right1);
        var draft = source.WithAshOfWar(item.Handle, BloodySlash, "Blood").WithNewEquipment(Katana)
            .WithNewEquipment(Helm).WithMissingLegendaryArmaments().WithItemQuantity(830, false, 1);
        var reset = draft.ResetEquipment();
        Assert.Equal(1, reset.InventoryChanges);
        Assert.Equal(source.Equipment.Pieces, reset.Equipment.Pieces);
        var undone = reset.WithItemQuantity(830, false, 5);
        Assert.False(undone.HasChanges);
        Export(undone);
        Assert.Equal(CurrentHash, Hash(Destination));
    }

    [Fact]
    public void CompleteCatalogAndEveryCompatibleAshCanBeStagedTogether()
    {
        var draft = Prepare();
        var names = new HashSet<uint>();
        var catalog = draft.Equipment.Catalog;
        Assert.Equal(487, catalog.Count(i => i.Kind == EquipmentKind.Hand));
        Assert.Equal(720, catalog.Count(i => i.Kind is not (EquipmentKind.Hand or EquipmentKind.Talisman)));
        Assert.Equal(154, catalog.Count(i => i.Kind == EquipmentKind.Talisman));
        foreach (var option in catalog)
        {
            draft = draft.WithNewEquipment(option.Id);
            var item = draft.Equipment.Pieces.Last();
            foreach (var skill in draft.Equipment.CompatibleSkills(item.Handle))
            {
                if (skill.Id == 0 || !names.Add(skill.Id)) continue;
                // Give each Ash an independent copy, even when several use the same weapon.
                draft = draft.WithNewEquipment(option.Id);
                var copy = draft.Equipment.Pieces.Last();
                draft = draft.WithAshOfWar(copy.Handle, skill.Id, skill.DefaultAffinity);
            }
        }
        Assert.Equal(116, names.Count);
        var loaded = Export(draft);
        var pieces = loaded.Equipment.Pieces;
        Assert.Equal(catalog.Count + 116 + 10, pieces.Count);
        Assert.Equal(116, pieces.Count(p => p.AshId != 0));
        var records = pieces.Where(p => p.Kind != EquipmentKind.Talisman).ToArray();
        Assert.Equal(records.Length, records.Select(p => p.Handle & 0xFFFF).Distinct().Count());
    }

    [Fact]
    public void SharedCapacityRejectsConflictsInBothEditOrders()
    {
        var original = Prepare();
        int bag = original.Layout.PlayerOffset + 0x3A4;
        int used = (int)Word(bag);
        for (int i = used; i < 0xA80 - 1; i++)
        {
            Put(bag + 4 + i * 12, 0xB0100000u + (uint)i);
            Put(bag + 8 + i * 12, 1);
            Put(bag + 12 + i * 12, (uint)i);
        }
        Put(bag, 0xA80 - 1);
        var full = Reload();
        Assert.Throws<InvalidDataException>(() => full.WithMissingLegendaryArmaments());
        Assert.False(full.HasChanges);
        var gear = full.WithNewEquipment(Katana);
        Assert.Throws<InvalidDataException>(() => gear.WithItemQuantity(2900, false, 3));
        Assert.Throws<InvalidDataException>(() => gear.WithNewEquipment(Helm));
        var goods = full.WithItemQuantity(2900, false, 3);
        Assert.Throws<InvalidDataException>(() => goods.WithNewEquipment(Helm));
        var result = Export(gear.WithItemQuantity(2900, true, 3));
        Assert.Equal(3071, result.Equipment.Pieces.Single(p => p.Id == Katana).Index);
        Assert.Equal(3, result.Inventory.Single(p => p.Item.Id == 2900).Quantity);
    }

    [Fact]
    public void FullMapAndHandleGenerationRolloverAreBounded()
    {
        var layout = Prepare().Layout;
        var table = new Dictionary<uint, int>();
        var entry = new byte[CharacterSize];
        const uint last = V260Inventory.ItemCount - 1;
        table.Add(0x80FF0000 | last, 0x30);
        table.Add(0x90800000, 0x45);
        var sparse = new EquipmentPool(table, [48, 56], entry, layout);
        Assert.Equal(0x80800001u, sparse.Next(0, 0x80000000));
        for (uint index = 1; index < last; index++) table.Add(0x90800000 | index, 0x45);
        var full = new EquipmentPool(table, [], entry, layout);
        Assert.Throws<InvalidDataException>(() => full.Next(0, 0x80000000));
    }

    [Fact]
    public void CombinedHistoryCapacityFailsBeforeExport()
    {
        var history = Prepare().Layout.HistoryOffset;
        Put(history, 13999);
        for (uint i = 1; i <= 13999; i++)
        {
            Put(history + (int)i * 8, i);
            Put(history + (int)i * 8 + 4, 1);
        }
        var draft = Reload().WithNewEquipment(Katana);
        var blade = draft.Equipment.Pieces.Last();
        Assert.Throws<InvalidDataException>(() => draft.WithAshOfWar(blade.Handle, Unsheathe, "Keen"));
        Assert.Throws<InvalidDataException>(() => draft.WithItemQuantity(2900, true, 1));
        Assert.Throws<InvalidDataException>(() => draft.WithNewEquipment(Helm));
        Assert.Equal(2, draft.WithNewEquipment(Katana).Equipment.Changes);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void SharedAshesCannotBeChangedAndUntaggedRecordsKeepTheirFormat()
    {
        var preview = Prepare();
        var sword = preview.Equipment.Pieces.Single(p => p.Slot == EquipmentSlot.Right1);
        int position = 0x30;
        uint gem = Word(position);
        Assert.Equal(12u, gem >> 28);
        while (Word(position) >> 28 == 12)
        {
            Put(position + 4, Word(position + 4) & 0x0FFFFFFF);
            position += 8;
        }
        // This Ash already belongs to one of the unowned world records.
        Put(sword.RecordOffset + 16, gem);
        var linked = Reload();
        Assert.Null(linked.Equipment.Error);
        Assert.Empty(linked.Equipment.CompatibleSkills(sword.Handle));
        Assert.Throws<InvalidDataException>(() => linked.WithAshOfWar(sword.Handle, BloodySlash, "Blood"));
        Put(sword.RecordOffset + 16, 0);
        var result = Export(Reload().WithAshOfWar(sword.Handle, BloodySlash, "Blood"));
        Assert.Equal(BloodySlash, result.Equipment.Pieces.Single(p => p.Handle == sword.Handle).AshId);
        Assert.Equal(BloodySlash, ReadUInt32LittleEndian(File.ReadAllBytes(Destination).AsSpan(Start + 0x34)));
    }
}
