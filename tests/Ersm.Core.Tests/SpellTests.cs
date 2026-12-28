using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class SpellTests : EditorFixture
{
    private const int Slot = 2;
    private static int Start => Entry(Slot);
    private CharacterEditPreview Prepare(byte origin = 0)
    {
        Save.SetNativeCharacter(Slot, "Aria", origin);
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
        var result = new SaveEditor(new SteamProfile(Profile.SteamId, Destination))
            .PreviewCharacterEdit(Hash(Destination), Slot);
        Assert.Null(result.SpellError);
        Assert.False(result.HasChanges);
        Assert.Equal(draft.Memorized, result.Memorized);
        Assert.Equal(draft.ActiveSpell, result.ActiveSpell);
        Assert.Equal(draft.Before, CurrentHash);
        return result;
    }

    [Fact]
    public void LegendaryBitsDoNotAffectSpiritAshesOrOtherTrophies()
    {
        var layout = Prepare().Layout;
        int trophy = layout.HistoryOffset - 0x20;
        Save.Bytes.AsSpan(Start + trophy, 16).Fill(0x80);
        var draft = Reload();
        Assert.Null(draft.SpellError);
        int[] ids = [4200, 4210, 4220, 4361, 6110, 6720, 7090];
        for (int i = 0; i < ids.Length; i++)
        {
            var single = draft.WithSpell(ids[i]);
            var entry = Save.Bytes.AsSpan(Start, CharacterSize).ToArray();
            single.Goods.Write(entry, layout, Slot, [], single.Equipment);
            Assert.Equal(128 | 1 << i, entry[trophy]);
            Assert.False(single.WithSpell(ids[i], false).HasChanges);
        }
        var full = draft.WithSpell(6110).WithMissingLegendarySpells().WithMemory([6110], 0);
        Assert.Equal(7, full.SpellChanges);
        Assert.Equal(0, full.InventoryChanges);
        Assert.False(full.ResetSpells().HasChanges);
        Assert.Same(full, full.WithMissingLegendarySpells());
        var result = Export(full);
        Assert.Equal(layout, result.Layout);
        Assert.Equal(7, result.SavedLegendarySpellCount);
        Assert.All(ids, id => Assert.True(result.Owns(id)));
        var bytes = File.ReadAllBytes(Destination);
        Assert.Equal(255, bytes[Start + trophy]);
        Assert.True(bytes.AsSpan(Start + trophy + 1, 15).SequenceEqual(Save.Bytes.AsSpan(Start + trophy + 1, 15)));
    }

    [Fact]
    public void EditStartingMagicAndCombineWithGearAndGoods()
    {
        var draft = Prepare(4);
        Assert.Null(draft.SpellError);
        Assert.Equal(new[] { 4000, 4070 }, draft.Memorized.Select(s => s.Id));
        Assert.Throws<InvalidDataException>(() => draft.WithSpell(4000, false));
        Assert.Throws<InvalidDataException>(() => draft.WithMemory([4000, 4000], 0));
        Assert.Throws<InvalidDataException>(() => draft.WithMemory([4200], 0));
        Assert.Throws<InvalidDataException>(() => draft.WithMemory([4000], 1));
        Assert.Throws<InvalidDataException>(() => draft.WithItemQuantity(4000, false, 0));
        var changed = draft.WithMemory([4070], 0).WithSpell(4000, false).WithSpell(6000)
            .WithMemory([6000, 4070], 1).WithItemQuantity(2900, false, 3).WithNewEquipment(9000000);
        var result = Export(changed);
        Assert.False(result.Owns(4000));
        Assert.True(result.Owns(6000));
        Assert.Equal(21, result.Layout.HistoryOffset - draft.Layout.HistoryOffset);
        Assert.Equal(3, result.Inventory.Single(i => i.Item.Id == 2900).Quantity);
        Assert.Contains(result.Equipment.Pieces, p => p.Id == 9000000);
    }

    [Fact]
    public void MemoryCountsSlotsAndTracksMoonOfNokstella()
    {
        const uint moon = 0xA0000000 | 1140;
        var draft = Prepare().WithSpell(4200).WithNewEquipment(0x20000000 | 1140);
        Assert.Throws<InvalidDataException>(() => draft.WithMemory([4200], 0));
        var full = draft.WithEquipped(moon, EquipmentSlot.Talisman1).WithMemory([4200], 0);
        Assert.Equal(3, full.MemoryUsed);
        Assert.Equal(4, full.MemoryCapacity);
        Assert.Throws<InvalidDataException>(() => full.WithoutEquippedTalisman(moon));
        var result = Export(full);
        Assert.Throws<InvalidDataException>(() => result.WithoutEquippedTalisman(moon));
        Assert.Equal(2, result.WithMemory([], -1).WithoutEquippedTalisman(moon).MemoryCapacity);
    }

    [Fact]
    public void EntireCatalogRoundTripsWithoutRefillsAndDlcFilterApplies()
    {
        var draft = Prepare();
        Assert.Equal(213, draft.SpellCatalog.Count);
        foreach (var spell in draft.SpellCatalog) draft = draft.WithSpell(spell.Id);
        var result = Export(draft);
        Assert.Equal(213, result.SpellCatalog.Count(s => result.Owns(s.Id)));
        Assert.Equal(draft.Layout, result.Layout);
        Save.Bytes[Start + draft.Layout.OwnerOffset + 0x29] = 0;
        var vanilla = Reload();
        Assert.Equal(171, vanilla.SpellCatalog.Count);
        Assert.Throws<InvalidDataException>(() => vanilla.WithSpell(2004320));
        Assert.Throws<InvalidDataException>(() => vanilla.WithSpell(99999));
    }

    [Fact]
    public void InvalidSpellChecksumLeavesOtherEditsAvailable()
    {
        var layout = Prepare().Layout;
        Save.Bytes[Start + layout.PlayerChecksumsOffset + 40] ^= 1;
        var broken = Reload();
        Assert.NotNull(broken.SpellError);
        Assert.Throws<InvalidDataException>(() => broken.WithSpell(4000));
        Assert.Throws<InvalidDataException>(() => broken.WithMemory([], -1));
        Assert.True(broken.WithName("Una").HasChanges);
    }

    [Fact]
    public void ForgetLastSpellAndKeepOwnershipAndPreviousProgress()
    {
        var original = Prepare(8);
        Assert.Single(original.Memorized);
        var result = Export(original.WithMemory([], -1));
        Assert.True(result.Owns(4390));
        Assert.Empty(result.Memorized);
        Assert.Equal(-1, result.ActiveSpell);
    }

    [Fact]
    public void EditingTheOrderAlonePreservesOwnershipAndCounters()
    {
        var original = Prepare(5);
        var draft = original.WithMemory([6000, 6421], 1);
        Assert.True(draft.SpellsChanged);
        Assert.Equal(0, draft.SpellChanges);
        Assert.False(draft.ResetSpells().HasChanges);
        var result = Export(draft);
        Assert.Equal(original.Inventory, result.Inventory);
        Assert.Equal(original.Layout, result.Layout);
    }
}
