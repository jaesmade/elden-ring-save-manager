using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class MapTests : EditorFixture
{
    private CharacterEditPreview Prepare()
    {
        Save.SetNativeCharacter(2, "Aria");
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, 2);
    }

    [Fact]
    public void FragmentExportCombinesWithVariableLengthChanges()
    {
        var initial = Prepare();
        Assert.Equal(24, initial.Maps.Count(m => !m.FogOnly));
        Assert.Throws<InvalidDataException>(() => initial.WithMaps([62053]));
        var draft = initial.WithMaps([62010, 62010, 62060, 62080])
            .WithGraces([76101]).WithNewEquipment(9000000).WithItemQuantity(2900, false, 3);
        Assert.Equal(3, draft.PendingMaps.Count);
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var saved = new SaveEditor(new SteamProfile(Profile.SteamId, Destination))
            .PreviewCharacterEdit(Hash(Destination), 2);
        Assert.False(saved.WithMaps([62010, 62060, 62080, -62010, -62060, -62080]).HasChanges);
        var bytes = File.ReadAllBytes(Destination);
        int flags = Entry(2) + Grace.Events(saved.Layout);
        Assert.Equal(0x60, bytes[flags + 4000] & 0x60);
        Assert.Equal(0x20, bytes[flags + 1501] & 0x20);
        Assert.Equal(initial.Before, CurrentHash);
    }

    [Fact]
    public void FogOnlyPreservesFlagsAndReservedBytes()
    {
        var initial = Prepare();
        var draft = initial.WithMaps([-62010]);
        Assert.True(draft.HasChanges);
        Assert.False(draft.WithMaps([]).HasChanges);
        Assert.Throws<InvalidDataException>(() => Editor.WriteCharacterEdit(draft, null, true, Closed));
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var bytes = File.ReadAllBytes(Destination);
        int fog = Entry(2) + MapReveal.Menu(initial.Layout) + 0x7F0;
        int start = Entry(2) + 16;
        Assert.True(bytes.AsSpan(start, fog - start).SequenceEqual(Save.Bytes.AsSpan(start, fog - start)));
        var expected = Save.Bytes.AsSpan(fog, 0x1A8).ToArray();
        // West Limgrave spans twelve cells per row across eight rows.
        for (int row = 0; row < 8; row++)
            for (int bit = 353 + row * 41; bit <= 364 + row * 41; bit++)
                expected[bit / 8] |= (byte)(1 << (bit % 8));
        Assert.Equal(expected, bytes.AsSpan(fog, expected.Length).ToArray());
        Assert.True(bytes.AsSpan(fog + expected.Length).SequenceEqual(Save.Bytes.AsSpan(fog + expected.Length)));
    }

    [Fact]
    public void BaseGameBulkSelectionExcludesShadowRegions()
    {
        var initial = Prepare();
        Save.Bytes[Entry(2) + initial.Layout.OwnerOffset + 0x29] = 0;
        Save.Write(Profile.FilePath);
        var plain = Editor.PreviewCharacterEdit(CurrentHash, 2);
        Assert.Equal(19, plain.Maps.Count(m => !m.FogOnly));
        Assert.Throws<InvalidDataException>(() => plain.WithMaps([62080]));
        Assert.Throws<InvalidDataException>(() => plain.WithMaps([-62080]));
        var draft = plain.WithMaps(plain.Maps.Select(m => m.Id));
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        var saved = new SaveEditor(new SteamProfile(Profile.SteamId, Destination))
            .PreviewCharacterEdit(Hash(Destination), 2);
        Assert.All(saved.Maps, m => Assert.True(m.Revealed));
        int shadow = Entry(2) + MapReveal.Menu(initial.Layout) + 0x7F0 + 211;
        Assert.True(File.ReadAllBytes(Destination).AsSpan(shadow, 0x1A8 - 211)
            .SequenceEqual(Save.Bytes.AsSpan(shadow, 0x1A8 - 211)));
    }

    [Fact]
    public void UnknownMenuDisablesMapChanges()
    {
        var initial = Prepare();
        Save.Bytes[Entry(2) + MapReveal.Menu(initial.Layout) + 2] = 0;
        Save.Write(Profile.FilePath);
        var unsupported = Editor.PreviewCharacterEdit(CurrentHash, 2);
        Assert.Empty(unsupported.Maps);
        Assert.Throws<InvalidDataException>(() => unsupported.WithMaps([62010]));
    }
}
