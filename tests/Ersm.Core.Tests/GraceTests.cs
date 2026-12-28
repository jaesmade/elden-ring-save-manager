using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class GraceTests : EditorFixture
{
    private CharacterEditPreview Prepare()
    {
        Save.SetNativeCharacter(2, "Aria");
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, 2);
    }

    [Fact]
    public void SelectiveUnlockPreservesUnrelatedBitsAndOtherSlots()
    {
        Save.SetNativeCharacter(1, "Other");
        var initial = Prepare();
        int start = Entry(2);
        int flags = start + Grace.Events(initial.Layout);
        Save.Bytes[flags + 3262] = 0x81;
        Save.Write(Profile.FilePath);
        var original = Editor.PreviewCharacterEdit(CurrentHash, 2);
        var draft = original.WithGraces([76101, 76101, 76102]);
        Assert.Equal(2, draft.PendingGraces.Count);
        Assert.False(draft.WithGraces([]).HasChanges);
        Assert.Throws<InvalidDataException>(() => Editor.WriteCharacterEdit(draft, null, true, Closed));
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var bytes = File.ReadAllBytes(Destination);
        var layout = CharacterLayout.Read(bytes.AsSpan(start, CharacterSize), Profile.SteamId, draft.Proposed.Character, 260);
        var expected = Save.Bytes.AsSpan(flags, V260StartingEvents.Size).ToArray();
        expected[3262] |= 6;
        Assert.Equal(expected, bytes.AsSpan(start + Grace.Events(layout), expected.Length).ToArray());
        Assert.True(bytes.AsSpan(Entry(1), CharacterSize).SequenceEqual(Save.Bytes.AsSpan(Entry(1), CharacterSize)));
        Assert.Equal(draft.Before, CurrentHash);
        var copy = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        Assert.False(copy.PreviewCharacterEdit(Hash(Destination), 2).WithGraces([76101, 76102]).HasChanges);
    }

    [Fact]
    public void UnlockAllEligibleAlongsideOtherVariableLengthChanges()
    {
        var original = Prepare();
        Assert.Equal(419, original.Graces.Count);
        var draft = original.WithGraces(original.Graces.Where(g => g.Blocked == null).Select(g => g.Id))
            .WithNewEquipment(9000000).WithItemQuantity(2900, false, 3).WithSpiritAsh(207000, 5);
        Assert.True(draft.PendingGraces.Count > 300);
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var copy = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        var saved = copy.PreviewCharacterEdit(Hash(Destination), 2);
        Assert.True(saved.Layout.HistoryOffset > original.Layout.HistoryOffset + 21);
        Assert.All(saved.Graces.Where(g => g.Blocked == null), g => Assert.True(g.Unlocked));
        Assert.Equal(5, saved.Spirits.Single(s => !s.Stored && s.Ash.Id == 207000).Level);
    }

    [Fact]
    public void FiltersExpansionAndChecksBossAndCapitalGates()
    {
        var original = Prepare();
        foreach (int id in new[] { 71000, 71122, 71102, 123 })
            Assert.Throws<InvalidDataException>(() => original.WithGraces([id]));
        Save.Bytes[Entry(2) + original.Layout.OwnerOffset + 0x29] = 0;
        Save.Bytes[Entry(2) + Grace.Events(original.Layout) + 11067800 / 8] |= 128;
        Save.Write(Profile.FilePath);
        var plain = Editor.PreviewCharacterEdit(CurrentHash, 2);
        Assert.Equal(314, plain.Graces.Count);
        Assert.Throws<InvalidDataException>(() => plain.WithGraces([76831]));
        Assert.Single(plain.WithGraces([71000]).PendingGraces);
    }
}
