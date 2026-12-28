using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class TalismanTests : EditorFixture
{
    private const int Slot = 2;
    private static int Start => Entry(Slot);
    private static uint Tag(uint id) => 0x20000000u | id;
    private static uint Direct(uint id) => 0xA0000000u | id;
    private static readonly uint[] Legendary = [1042, 1051, 1140, 1221, 3060, 3070, 3090, 4003];

    private CharacterEditPreview Prepare(byte gift = 0)
    {
        Save.SetNativeCharacter(Slot, "Aria", 0, gift);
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
        Assert.Equal(draft.ProposedStats, result.OriginalStats);
        Assert.False(result.HasChanges);
        return result;
    }

    private void Put(int offset, uint value) => WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + offset), value);

    [Fact]
    public void BaseGameOffersEightLegendariesAndRecordsOnlyTheSelectedBit()
    {
        var layout = Prepare().Layout;
        Save.Bytes.AsSpan(Start + layout.OwnerOffset + 0x28, 4).Clear();
        var original = Reload();
        Assert.Equal(115, original.Equipment.Catalog.Count(o => o.Kind == EquipmentKind.Talisman));
        Assert.Equal(Legendary.Select(Tag), original.Equipment.MissingLegendaryTalismans.Select(i => i.Id).Order());
        Assert.Throws<InvalidDataException>(() => original.WithNewEquipment(Tag(7000)));
        Assert.Throws<InvalidDataException>(() => original.WithNewEquipment(Tag(6100)));
        for (int bit = 0; bit < Legendary.Length; bit++)
        {
            var draft = original.WithNewEquipment(Tag(Legendary[bit]));
            var gear = draft.Equipment;
            Assert.Equal(1, gear.LegendaryTalismanCount);
            Assert.Equal(0, gear.LegendaryCount);
            Assert.Equal(9, gear.MissingLegendaryArmaments.Count);
            Assert.Null(gear.Expansion(layout, 0));
            var item = gear.Pieces.Last();
            Assert.Equal(Direct(Legendary[bit]), item.Handle);
            Assert.Equal(new[] { EquipmentSlot.Talisman1 }, gear.CompatibleSlots(item.EditKey));
            Assert.Throws<InvalidDataException>(() => draft.WithNewEquipment(Tag(item.Id)));
            Assert.Throws<InvalidDataException>(() => draft.WithEquipped(item.EditKey, EquipmentSlot.Talisman2));
            var entry = Save.Bytes.AsSpan(Start, CharacterSize).ToArray();
            var profile = Save.Bytes.AsSpan(SaveLayout.Profile(Slot), ProfileSize).ToArray();
            gear.Write(entry, profile, layout, Slot, []);
            Assert.Equal(1u << bit, ReadUInt32LittleEndian(entry.AsSpan(layout.HistoryOffset - 0x10)));
            Assert.Equal(0, draft.ResetEquipment().Equipment.LegendaryTalismanCount);
        }
    }

    [Fact]
    public void CollectBothSetsWithRefillsAndEquippedAshWithoutConsumingTalismanRecords()
    {
        var layout = Prepare().Layout;
        int trophy = layout.HistoryOffset - 0x34;
        Save.Bytes.AsSpan(Start + trophy + 4, 48).Fill(0xA6);
        Save.Bytes[Start + trophy + 0x24] = 2;
        var original = Reload();
        Assert.Equal(1, original.Equipment.SavedLegendaryTalismanCount);
        Assert.Equal(8, original.Equipment.MissingLegendaryTalismans.Count);
        var draft = original.WithNewEquipment(Tag(3070)).WithNewEquipment(9000000);
        var katana = draft.Equipment.Pieces.Last();
        draft = draft.WithAshOfWar(katana.Handle, 11400, "Keen")
            .WithMissingLegendaryTalismans().WithMissingLegendaryArmaments()
            .WithItemQuantity(2900, false, 2).WithEquipped(Direct(3070), EquipmentSlot.Talisman1);
        Assert.Same(draft, draft.WithMissingLegendaryTalismans());
        Assert.Equal(8, draft.Equipment.LegendaryTalismanCount);
        Assert.Equal(9, draft.Equipment.LegendaryCount);
        var result = Export(draft);
        Assert.Equal(130, result.Layout.PlayerOffset - layout.PlayerOffset);
        Assert.Equal(138, result.Layout.HistoryOffset - layout.HistoryOffset);
        Assert.Equal(8, result.Equipment.SavedLegendaryTalismanCount);
        Assert.Empty(result.Equipment.MissingLegendaryTalismans);
        Assert.Equal(11400u, result.Equipment.Pieces.Single(p => p.Handle == katana.Handle).AshId);
        var bytes = File.ReadAllBytes(Destination);
        var expected = Save.Bytes.AsSpan(Start + trophy, 0x34).ToArray();
        expected[4] = 0xFF;
        expected[5] |= 1;
        expected[0x24] = 0xFF;
        int history = Start + result.Layout.HistoryOffset;
        Assert.Equal(expected, bytes.AsSpan(history - 0x34, expected.Length).ToArray());
        uint Read(int offset) => ReadUInt32LittleEndian(bytes.AsSpan(offset));
        var ids = Enumerable.Range(1, (int)Read(history)).Select(i => Read(history + i * 8)).ToArray();
        foreach (uint id in Legendary)
        {
            var item = Assert.Single(result.Equipment.Pieces, p => p.Handle == Direct(id));
            Assert.Single(ids, value => value == Tag(id));
            Assert.Equal(Direct(id), Read(Start + result.Layout.PlayerOffset + 0x3A8 + (item.Index - 0x180) * 12));
        }
    }

    [Fact]
    public void ReplacingEquippedKeepsakeAndStoredCopyKeepsPositionsAndDistinctLinks()
    {
        var layout = Prepare(1).Layout;
        int bag = layout.StorageOffset;
        Put(bag, 1);
        Put(bag + 4, Direct(1000));
        Put(bag + 8, 1);
        Put(bag + 12, 42);
        var original = Reload();
        var held = original.Equipment.Pieces.Single(p => p.Slot == EquipmentSlot.Talisman1);
        var chest = original.Equipment.Pieces.Single(p => p.Stored);
        Assert.NotEqual(held.EditKey, chest.EditKey);
        Assert.Throws<InvalidDataException>(() => original.WithTalisman(Direct(1000), Tag(1042)));
        Assert.Throws<InvalidDataException>(() => original.WithoutEquippedTalisman(Direct(1000)));
        Assert.Empty(original.Equipment.CompatibleSlots(chest.EditKey));
        var draft = original.WithTalisman(held.EditKey, Tag(1042)).WithTalisman(chest.EditKey, Tag(3070));
        Assert.Equal(6, draft.Equipment.MissingLegendaryTalismans.Count);
        Assert.False(draft.ResetEquipment().HasChanges);
        Assert.Equal(new Vital(542, 542, 522), draft.ProposedStats!.Hp);
        Assert.Equal(new Vital(106, 106, 97), draft.ProposedStats.Stamina);
        Assert.False(draft.ProposedStats.CrimsonAmber);
        Assert.Equal(original.Original, draft.Proposed);
        var result = Export(draft);
        Assert.Equal(layout, result.Layout);
        var bytes = File.ReadAllBytes(Destination);
        uint Read(int offset) => ReadUInt32LittleEndian(bytes.AsSpan(offset));
        int player = Start + layout.PlayerOffset;
        const int word = 17 * 4;
        Assert.Equal(Direct(3070), Read(Start + bag + 4));
        Assert.Equal(42u, Read(Start + bag + 12));
        Assert.Equal((uint)held.Index, Read(player + 0x280 + word));
        Assert.Equal(1042u, Read(player + 0x2F4 + word));
        Assert.Equal(Direct(1042), Read(player + 0x34C + word));
        Assert.Equal(Tag(1042), Read(Start + layout.EquippedIdsOffset + word));
        Assert.Equal(Direct(1042), Read(SaveLayout.Profile(Slot) + 0x17E + word));
        Assert.Equal(1042u, Read(SaveLayout.Profile(Slot) + 0x1D6 + word));
        Assert.Equal(1, bytes[player + 0xBB]);
        Assert.Equal(2, result.Equipment.SavedLegendaryTalismanCount);
        Assert.Equal(522, result.WithoutEquippedTalisman(held.EditKey).ProposedStats!.Hp.Maximum);
    }

    [Fact]
    public void EquippingSealsAndVariantsRecalculatesBarsWithoutChangingLevelOrHealing()
    {
        var layout = Prepare().Layout;
        Save.Bytes[Start + layout.PlayerOffset + 0xBE] = 3;
        Put(layout.PlayerOffset + 8, 100);
        var original = Reload();
        var equipped = original.WithMissingLegendaryTalismans()
            .WithEquipped(Direct(1051), EquipmentSlot.Talisman1)
            .WithEquipped(Direct(1221), EquipmentSlot.Talisman2)
            .WithEquipped(Direct(1042), EquipmentSlot.Talisman3)
            .WithNewEquipment(Tag(7000)).WithEquipped(Direct(7000), EquipmentSlot.Talisman4);
        Assert.Equal(original.Original, equipped.Proposed);
        Assert.Equal(original.OriginalRunes, equipped.ProposedRunes);
        var stats = equipped.ProposedStats!;
        Assert.Equal(original.OriginalStats!.Attributes, stats.Attributes);
        Assert.Equal(new Vital(100, 745, 652), stats.Hp);
        Assert.Equal(new Vital(95, 95, 95), stats.Fp);
        Assert.Equal(new Vital(116, 116, 106), stats.Stamina);
        var high = equipped.WithLevel(713);
        Assert.Equal(2100, high.ProposedStats!.Hp.Base);
        Assert.Equal(100, high.ProposedStats.Hp.Current);
        Assert.Equal(450, high.ProposedStats.Fp.Base);
        var otherOrder = original.WithLevel(713).WithNewEquipment(Tag(1051)).WithEquipped(Direct(1051), EquipmentSlot.Talisman1);
        Assert.Equal(otherOrder.ProposedStats, high.WithoutEquippedTalisman(Direct(1221))
            .WithoutEquippedTalisman(Direct(1042)).WithoutEquippedTalisman(Direct(7000)).ProposedStats);
        var result = Export(equipped.WithLevel(40));
        Assert.Equal(40, result.OriginalStats!.Level);
    }

    [Fact]
    public void IncompatibleCopiesCanDisplaceButCannotStackAndUnequipPreservesInventory()
    {
        var layout = Prepare(1).Layout;
        Save.Bytes[Start + layout.PlayerOffset + 0xBE] = 1;
        var draft = Reload().WithNewEquipment(Tag(7000)).WithNewEquipment(Tag(3070))
            .WithEquipped(Direct(3070), EquipmentSlot.Talisman2);
        Assert.Equal(new[] { EquipmentSlot.Talisman1 }, draft.Equipment.CompatibleSlots(Direct(7000)));
        Assert.Throws<InvalidDataException>(() => draft.WithEquipped(Direct(7000), EquipmentSlot.Talisman2));
        Assert.Throws<InvalidDataException>(() => draft.WithTalisman(Direct(3070), Tag(1001)));
        Assert.Throws<InvalidDataException>(() => draft.WithTalisman(Direct(3070), Tag(1000)));
        Assert.Throws<InvalidDataException>(() => draft.WithTalisman(Direct(3070), 9000000));
        var swapped = draft.WithEquipped(Direct(7000), EquipmentSlot.Talisman1);
        Assert.Equal(574, swapped.ProposedStats!.Hp.Maximum);
        var result = Export(swapped.WithoutEquippedTalisman(Direct(7000)));
        Assert.Equal(522, result.OriginalStats!.Hp.Maximum);
        Assert.DoesNotContain(result.Equipment.Pieces, p => p.Slot == EquipmentSlot.Talisman1);
        Assert.Equal(3, result.Equipment.Pieces.Count(p => p.Kind == EquipmentKind.Talisman));
    }

    [Fact]
    public void RestrictsConflictingVariantsButAllowsDistinctStackableTalismans()
    {
        var layout = Prepare().Layout;
        Save.Bytes[Start + layout.PlayerOffset + 0xBE] = 1;
        var original = Reload();
        foreach (var (first, second, allowed) in new (uint, uint, bool)[]
        {
            (1050, 1051, false), (1220, 1221, false), (1042, 1040, false), (4003, 4002, false),
            (3070, 8190, false), (2100, 8070, false), (6080, 6090, false), (1150, 7030, false),
            (3000, 3001, true), (3040, 3050, true), (2150, 8070, true), (1051, 1221, true)
        })
        {
            var draft = original.WithNewEquipment(Tag(first)).WithNewEquipment(Tag(second))
                .WithEquipped(Direct(first), EquipmentSlot.Talisman1);
            var choices = draft.Equipment.CompatibleSlots(Direct(second));
            Assert.Contains(EquipmentSlot.Talisman1, choices);
            Assert.Equal(allowed, choices.Contains(EquipmentSlot.Talisman2));
        }
    }

    [Fact]
    public void ProtectsUnrecognizedBarsStacksAndMemorySlots()
    {
        var layout = Prepare(1).Layout;
        Put(layout.PlayerOffset + 0x0C, 600);
        var modified = Reload();
        Assert.Throws<InvalidDataException>(() => modified.WithoutEquippedTalisman(Direct(1000)));
        Assert.Equal(600, modified.WithNewEquipment(Tag(1042)).ProposedStats!.Hp.Maximum);
        Put(layout.PlayerOffset + 0x0C, 553);
        var item = modified.Equipment.Pieces.Single(p => p.Id == 1000);
        int position = layout.PlayerOffset + 0x3A8 + (item.Index - 0x180) * 12;
        Put(position + 4, 2);
        var stack = Reload();
        Assert.Throws<InvalidDataException>(() => stack.WithTalisman(item.EditKey, Tag(1140)));
        Put(position + 4, 1);
        var moon = Export(Reload().WithTalisman(item.EditKey, Tag(1140)));
        File.ReadAllBytes(Destination).CopyTo(Save.Bytes, 0);
        Put(moon.Layout.PlayerOffset + 0x93B4 + 2 * 8, 4000);
        var protectedDraft = Reload();
        Assert.Throws<InvalidDataException>(() => protectedDraft.WithoutEquippedTalisman(Direct(1140)));
        Assert.Throws<InvalidDataException>(() => protectedDraft.WithTalisman(item.EditKey, Tag(3070)));
    }
}
