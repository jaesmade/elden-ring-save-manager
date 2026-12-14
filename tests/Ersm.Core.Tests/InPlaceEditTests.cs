namespace Ersm.Core.Tests;

// Apply operations lock the Steam ID even when the synthetic profiles use different folders.
[Collection("Steam profile edits")]
public sealed class InPlaceEditTests : EditorFixture
{
    private SaveEditor Steam => new(Profile, Path.Combine(Root.FullName, "game"));

    [Fact]
    public void DeactivatesOnlyTheSelectedSlotThenReusesItAndRestoresThePackage()
    {
        for (int n = 2; n <= 10; n++) Save.SetCharacter(n, "Mira", (uint)n, 600);
        Save.Write(Profile.FilePath);
        var editor = Steam;
        string backup = Profile.FilePath + ".bak";
        File.WriteAllText(backup, "game-owned");
        string package = Path.Combine(Root.FullName, "mira.ersmchar");
        editor.ExportPackage(CurrentHash, 3, package);
        var preview = editor.PreviewDeletion(CurrentHash, 3);
        File.Copy(Profile.FilePath, Destination);
        editor.WriteDeletion(preview, null, true, Closed);
        Assert.Equal(preview.Proposed.Slots, SaveReader.Read(Profile.FilePath).Slots);
        var diff = DeletionComparison.Compare(Destination, Profile.FilePath, 3);
        Assert.Equal(0, diff.EntryData.ChangedBytes);
        Assert.Equal(0, diff.EntryChecksum.ChangedBytes);
        Assert.Equal(0, diff.LoadProfile.ChangedBytes);
        Assert.Equal(0, diff.OtherChangedBytes);
        Assert.True(diff.GlobalChecksum.ChangedBytes > 0);
        Assert.Throws<InvalidDataException>(() => editor.WriteDeletion(preview, null, true, Closed));

        var copy = editor.PreviewCopy(CurrentHash).Select(1, 3);
        editor.WriteCopy(copy, null, true, false, Closed);
        Assert.Equal(copy.After.Slots, SaveReader.Read(Profile.FilePath).Slots);
        var restore = editor.PreviewPackage(package, CurrentHash);
        Assert.Throws<InvalidDataException>(() => editor.WriteCharacter(restore, 3, null, true, false, Closed));
        editor.WriteCharacter(restore, 3, null, true, true, Closed);
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Equal("game-owned", File.ReadAllText(backup));
        Assert.Empty(Root.GetFiles("*.previous", SearchOption.AllDirectories));
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void SwapsInPlaceAndReopensTheLastCharacterAfterMovingIt()
    {
        var editor = Steam;
        string initial = CurrentHash;
        var swap = new SwapPreview(Profile.FilePath, SaveReader.Read(Profile.FilePath), initial, 1, 10);
        editor.WriteSwap(swap, null, true, Closed);
        var moved = editor.PreviewDeletion(CurrentHash, 10);
        Assert.True(moved.LastCharacter);
        Assert.Equal(swap.SecondAfter, moved.Selected);
        editor.WriteDeletion(moved, null, true, Closed);
        Assert.All(SaveReader.Read(Profile.FilePath).Slots, s => Assert.Null(s.Character));
        Assert.Single(Root.GetFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void OnlyExplicitSteamEditsCanReplaceTheSelectedFile()
    {
        var preview = Editor.PreviewDeletion(CurrentHash, 1);
        Assert.False(Editor.CanApply);
        Assert.True(Steam.CanApply);
        Assert.False(SaveEditor.ForSteamProfile(Profile).CanApply);
        Assert.False(new SaveEditor(Profile with { FilePath = Profile.FilePath + ".bak" },
            Path.Combine(Root.FullName, "game")).CanApply);
        Assert.Throws<InvalidDataException>(() => Editor.WriteDeletion(preview, null, true, Closed));
        Assert.Throws<InvalidDataException>(() => Steam.WriteDeletion(preview, null, false, Closed));
        Assert.Throws<IOException>(() => Steam.ExportDeletion(preview, Profile.FilePath, true));
        Assert.Throws<InvalidDataException>(() => Steam.WriteDeletion(preview, null, true, () => GameState.Unknown));
        int calls = 0;
        Assert.Throws<InvalidDataException>(() => Steam.WriteDeletion(preview, null, true,
            () => ++calls == 1 ? GameState.Closed : GameState.Running));
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Single(Root.GetFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void InterruptedOrStaleEditsNeverReplaceNewerData()
    {
        var editor = Steam;
        var preview = editor.PreviewDeletion(CurrentHash, 1);
        Assert.Throws<IOException>(() => editor.WriteDeletion(preview, null, true, Closed,
            () => throw new IOException("Interrupted")));
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Throws<InvalidDataException>(() => editor.WriteDeletion(preview, null, true, Closed, () =>
        {
            Save.SetCharacter(2, "New", 22, 123);
            Save.Write(Profile.FilePath);
        }));
        Assert.True(Save.Bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Profile.FilePath)));
        Assert.Single(Root.GetFiles("*", SearchOption.AllDirectories));
    }
}
