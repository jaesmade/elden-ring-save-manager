using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class DeletionPreviewTests : EditorFixture
{
    [Fact]
    public void PreviewsOnlyTheSelectedMiraWithoutWritingFiles()
    {
        Save.SetCharacter(3, "Mira", 40, 7800);
        Save.SetCharacter(7, "Rowan", 90, 30000);
        Save.Write(Profile.FilePath);
        var preview = Editor.PreviewDeletion(CurrentHash, 3);
        Assert.False(preview.LastCharacter);
        Assert.Equal(new SaveSlot(3, new Character("Mira", 40, TimeSpan.FromSeconds(7800))), preview.Selected);
        Assert.Null(preview.Proposed.Slots[2].Character);
        Assert.Equal(preview.Current.Slots.Where(s => s.Number != 3), preview.Proposed.Slots.Where(s => s.Number != 3));
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Single(Root.GetFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void FlagsLastCharacterWithoutPublishingAnEmptyRoster()
    {
        var preview = Editor.PreviewDeletion(CurrentHash, 1);
        Assert.True(preview.LastCharacter);
        Assert.Equal(preview.Before, CurrentHash);
        Assert.NotNull(SaveReader.Read(Profile.FilePath).Slots[0].Character);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void RejectsEmptyStaleOrIncompatibleSelections()
    {
        var preview = Editor.PreviewDeletion(CurrentHash, 1);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewDeletion(CurrentHash, 2));
        Assert.Throws<InvalidDataException>(() => Editor.PreviewDeletion(CurrentHash, 11));
        Save.SetCharacter(7, "Later", 1, 2);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewDeletion(preview.Before, 1));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784), 251);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewDeletion(CurrentHash, 1));
    }
}
