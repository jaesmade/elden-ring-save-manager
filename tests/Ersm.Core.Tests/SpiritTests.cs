using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class SpiritTests : EditorFixture
{
    private const int Slot = 2;
    private static int Start => Entry(Slot);
    private static readonly int[] Legendary = [200000, 207000, 223000, 256000, 257000, 258000];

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
        Assert.Null(result.InventoryError);
        Assert.False(result.HasChanges);
        Assert.Equal(draft.Spirits.Select(s => s with { OriginalLevel = s.Level }), result.Spirits);
        return result;
    }

    private uint Word(int pos) => ReadUInt32LittleEndian(Save.Bytes.AsSpan(Start + pos));
    private void Put(int pos, uint value) => WriteUInt32LittleEndian(Save.Bytes.AsSpan(Start + pos), value);

    [Fact]
    public void EachLegendaryHasOneIndependentBitAcrossAllUpgradeLevels()
    {
        var layout = Prepare().Layout;
        int trophy = layout.HistoryOffset - 0x20;
        Put(trophy, 0xA72CE042);
        var original = Reload();
        Assert.Equal(Legendary, original.MissingLegendarySpirits.Select(a => a.Id).Order());
        for (int i = 0; i < Legendary.Length; i++)
        {
            for (int level = 0; level <= 10; level++)
            {
                var draft = original.WithSpiritAsh(Legendary[i], level);
                Assert.Equal(1, draft.LegendarySpiritCount);
                Assert.Equal(2, draft.LegendarySpellCount);
                Assert.Equal(1, draft.SpiritChanges);
                Assert.Equal(0, draft.InventoryChanges);
                Assert.Equal(0, draft.SpellChanges);
                Assert.Equal(0xE042 | (1 << (7 + i)), draft.Goods.Trophies);
            }
            var single = original.WithSpiritAsh(Legendary[i], 10);
            var entry = Save.Bytes.AsSpan(Start, CharacterSize).ToArray();
            single.Goods.Write(entry, layout, Slot, [], single.Equipment);
            Assert.Equal(0xA72CE042u | (1u << (7 + i)), ReadUInt32LittleEndian(entry.AsSpan(trophy)));
        }
    }

    [Fact]
    public void BothCollectionsSurviveMixedEditsAndResetIndependently()
    {
        int trophy = Prepare().Layout.HistoryOffset - 0x20;
        Put(trophy, 0x7C01E080);
        var original = Reload();
        var draft = original.WithSpiritAsh(207000, 4, true).WithSpiritAsh(223000, 1);
        Assert.Equal(4, draft.MissingLegendarySpirits.Count);
        draft = draft.WithMissingLegendarySpells().WithMissingLegendarySpirits(10)
            .WithNewEquipment(9000000).WithItemQuantity(2900, false, 3);
        Assert.Same(draft, draft.WithMissingLegendarySpirits());
        Assert.Equal(6, draft.SpiritChanges);
        Assert.Equal(1, draft.InventoryChanges);
        Assert.Equal(7, draft.SpellChanges);
        Assert.Equal(0xE080, draft.ResetSpells().ResetSpirits().Goods.Trophies);
        Assert.Equal(0xE0FF, draft.ResetSpirits().Goods.Trophies);
        Assert.Equal(0xFF80, draft.ResetSpells().Goods.Trophies);
        var result = Export(draft);
        Assert.Equal(6, result.SavedLegendarySpiritCount);
        Assert.Equal(7, result.SavedLegendarySpellCount);
        Assert.Equal(4, result.Spirits.Single(s => s.Ash.Id == 207000 && s.Stored).Level);
        Assert.Equal(1, result.Spirits.Single(s => s.Ash.Id == 223000 && !s.Stored).Level);
        Assert.Equal(21, result.Layout.HistoryOffset - original.Layout.HistoryOffset);
        var bytes = File.ReadAllBytes(Destination);
        Assert.Equal(0x7C01FFFFu, ReadUInt32LittleEndian(bytes.AsSpan(Start + result.Layout.HistoryOffset - 0x20)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(15)]
    public void UpgradingLinkedKeepsakePreservesIndexOrderAndMirrors(int slot)
    {
        var layout = Prepare(4).Layout;
        int player = layout.PlayerOffset;
        int first = player + 0x9428;
        int mirror = layout.EquippedIdsOffset + 0x58;
        uint position = Word(first + 4);
        int offset = first + 8 * slot + (slot >= 10 ? 4 : 0);
        if (slot != 0)
        {
            Put(offset, Word(first));
            Put(offset + 4, position);
            Put(first, 0);
            Put(first + 4, uint.MaxValue);
            Put(player + 0x9478, uint.MaxValue);
            Put(mirror + 4 * slot, Word(mirror));
            Put(mirror, uint.MaxValue);
            var ids = new byte[64];
            ids.AsSpan().Fill(0xFF);
            WriteUInt32LittleEndian(ids.AsSpan(4 * slot), 203000);
            WriteUInt32LittleEndian(ids.AsSpan(40), 115);
            if (slot == 10) WriteUInt32LittleEndian(ids.AsSpan(40), 203000);
            Put(layout.PlayerChecksumsOffset + 36, V260StartingTail.Checksum(ids));
        }
        var original = Reload();
        var item = original.Spirits.Single(s => s.Ash.Id == 203000 && !s.Stored);
        Assert.True(item.Linked);
        Assert.Throws<InvalidDataException>(() => original.WithSpiritAsh(203000, null));
        var draft = original.WithSpiritAsh(203000, 10);
        Assert.False(draft.ResetSpirits().HasChanges);
        var result = Export(draft);
        Assert.Equal(layout, result.Layout);
        var bytes = File.ReadAllBytes(Destination);
        uint Read(int pos) => ReadUInt32LittleEndian(bytes.AsSpan(Start + pos));
        int itemPos = player + 0x3A8 + ((int)position - 0x180) * 12;
        Assert.Equal(0xB0000000u | 203010, Read(itemPos));
        Assert.Equal(Read(itemPos), Read(offset));
        Assert.Equal(position, Read(offset + 4));
        Assert.Equal(Word(itemPos + 8), Read(itemPos + 8));
        Assert.Equal(0x40000000u | 203010, Read(mirror + slot * 4));
        Assert.Equal(4, bytes[Start + player + 0xBB]);
    }

    [Fact]
    public void AllAshesRoundTripWithoutRefillsAndRespectExpansionMarkers()
    {
        var draft = Prepare();
        Assert.Equal(84, draft.Spirits.Count(s => !s.Stored));
        foreach (var row in draft.Spirits.Where(s => !s.Stored))
            draft = draft.WithSpiritAsh(row.Ash.Id, 10);
        var result = Export(draft);
        Assert.Equal(draft.Layout, result.Layout);
        Assert.Equal(84, result.Spirits.Count(s => s.Level == 10));
        Assert.True(result.WithSpiritAsh(207000, null).HasChanges);
        Assert.Equal(6, result.WithSpiritAsh(207000, null).LegendarySpiritCount);
        Save.Bytes[Start + draft.Layout.OwnerOffset + 0x29] = 0;
        var vanilla = Reload();
        Assert.Equal(64, vanilla.Spirits.Count(s => !s.Stored));
        foreach (int id in new[] { 2200000, 2216000, 207001, 999999 })
            Assert.Throws<InvalidDataException>(() => vanilla.WithSpiritAsh(id, 0));
        foreach (int level in new[] { -1, 11 })
            Assert.Throws<InvalidDataException>(() => vanilla.WithSpiritAsh(207000, level));
        Assert.Throws<InvalidDataException>(() => vanilla.WithItemQuantity(207000, false, 1));
    }

    [Fact]
    public void ExistingCopiesUpgradeIndependentlyAndRemovalPreservesHistory()
    {
        var original = Prepare().WithSpiritAsh(207000, 3).WithSpiritAsh(207000, 7, true);
        var editor = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        editor.WriteCharacterEdit(original, null, true, Closed);
        var next = editor.PreviewCharacterEdit(CurrentHash, Slot);
        var result = Export(next.WithSpiritAsh(207000, null).WithSpiritAsh(207000, 0, true));
        Assert.Null(result.Spirits.Single(s => s.Ash.Id == 207000 && !s.Stored).Level);
        Assert.Equal(0, result.Spirits.Single(s => s.Ash.Id == 207000 && s.Stored).Level);
        Assert.Equal(1, result.LegendarySpiritCount);
        var bytes = File.ReadAllBytes(Destination);
        int history = Start + result.Layout.HistoryOffset;
        var ids = Enumerable.Range(1, ReadInt32LittleEndian(bytes.AsSpan(history)))
            .Select(i => ReadUInt32LittleEndian(bytes.AsSpan(history + 8 * i))).ToArray();
        foreach (uint id in new uint[] { 207000, 207003, 207007 }) Assert.Contains(0x40000000u | id, ids);
    }

    [Fact]
    public void InvalidLinksAndDuplicateLevelsCannotBeOverwritten()
    {
        var layout = Prepare(4).Layout;
        int mirror = layout.EquippedIdsOffset + 0x58;
        Put(mirror, 0x40000000u | 203001);
        var bad = Reload();
        Assert.Throws<InvalidDataException>(() => bad.WithSpiritAsh(203000, 8));
        int bag = layout.PlayerOffset + 0x3A4;
        for (int i = 0; i < 2; i++)
        {
            int pos = bag + 4 + (60 + i) * 12;
            Put(pos, 0xB0000000u | (207000u + (uint)i));
            Put(pos + 4, 1);
        }
        Put(bag, Word(bag) + 2);
        bad = Reload();
        Assert.Throws<InvalidDataException>(() => bad.WithSpiritAsh(207000, 5));
        Assert.DoesNotContain(bad.MissingLegendarySpirits, s => s.Id == 207000);
        Assert.True(bad.WithSpiritAsh(200000, 10).HasChanges);
    }
}
