using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class DirectCopyTests : EditorFixture
{
    private string Other => Path.Combine(Root.FullName, "other.sl2.bak");

    [Theory]
    [InlineData("ER0000.sl2", "ER0000.sl2")]
    [InlineData("Mira 01.SL2", "Mira 01.SL2")]
    [InlineData("ER0000.sl2.bak", "ER0000.sl2")]
    [InlineData("Mira.v2.bak", "Mira.v2.sl2")]
    public void SuggestsOnlyTheSelectedSaveName(string input, string expected)
    {
        var editor = new SaveEditor(Profile with { FilePath = Path.Combine(Root.FullName, input) });
        Assert.Equal(expected, editor.SaveFileName);
    }

    [Fact]
    public void DuplicatesThirdSlotIntoSeventh()
    {
        for (int n = 2; n <= 7; n++) Save.SetCharacter(n, "Mira", (uint)n, 300, active: n != 7);
        Save.Bytes[768 + 2621456 * 3 - 1] = 65;
        Save.Bytes[0x1901D0E + 588 * 3 - 1] = 74;
        Save.Write(Profile.FilePath);
        var preview = Editor.PreviewCopy(CurrentHash);
        Assert.Equal(7, preview.SuggestedSlot);
        Assert.Throws<InvalidDataException>(() => preview.Select(7, 8));
        Assert.Throws<InvalidDataException>(() => preview.Select(3, 3));
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCopy(CurrentHash, Profile.FilePath).Select(3, 3));
        Assert.Throws<InvalidDataException>(() => preview.Select(0, 7));
        Assert.Throws<InvalidDataException>(() => preview.Select(3, 11));
        var copy = preview.Select(3, 7);
        Assert.False(copy.ReplacesCharacter);
        Assert.Null(preview.Current.Slots[6].Character);
        Assert.Equal(copy.Incoming.Character, copy.After.Slots[6].Character);
        Editor.ExportCopy(copy, Destination, true, false, Closed);
        Assert.Equal(copy.After.Slots, SaveReader.Read(Destination).Slots);
        AssertTransfer(Save.Bytes, Save.Bytes, 3, 7, Destination);
        Assert.Equal(preview.Before, CurrentHash);
    }

    [Fact]
    public void ReplacesMatchingSlotAcrossSavesWithoutChangingEitherInput()
    {
        for (int n = 2; n <= 10; n++) Save.SetCharacter(n, "Mira", (uint)n, 180);
        Save.Write(Profile.FilePath);
        var other = new SampleSave();
        other.SetCharacter(3, "Mira", 55, 360);
        other.SetCharacter(5, "Someone else", 1, 2);
        other.Write(Other);
        var preview = Editor.PreviewCopy(CurrentHash, Other);
        Assert.Null(preview.SuggestedSlot);
        Assert.Equal(File.GetLastWriteTime(Other), preview.SourceModified);
        var copy = preview.Select(3, 3);
        Assert.True(copy.ReplacesCharacter);
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, false, true, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, false, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, true, () => GameState.Unknown));
        Assert.Throws<IOException>(() => Editor.ExportCopy(copy, Other, true, true, Closed));
        Assert.False(File.Exists(Destination));
        Editor.ExportCopy(copy, Destination, true, true, Closed);
        AssertTransfer(Save.Bytes, other.Bytes, 3, 3, Destination);
        Assert.Equal(preview.SourceHash, Hash(Other));
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Equal(3, Root.GetFiles("*", SearchOption.AllDirectories).Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsChangesToEitherInputBeforeAndDuringExport(bool source)
    {
        Save.Write(Other);
        var preview = Editor.PreviewCopy(CurrentHash, Other);
        var copy = preview.Select(1, 2);
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, false, Closed, () =>
        {
            Save.SetCharacter(9, "New", 9, 99);
            Save.Write(source ? Other : Profile.FilePath);
        }));
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, false, Closed));
        if (!source) Assert.Throws<InvalidDataException>(() => Editor.PreviewCopy(preview.Before));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Directory.GetFiles(Root.FullName, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void RejectsCorruptIncompatibleAndMixedVersionSaves()
    {
        string before = CurrentHash;
        var foreign = new SampleSave(Profile.SteamId + 1);
        foreign.SetCharacter(1, "Mira", 100, 600);
        foreign.Write(Other);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCopy(before, Other));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 251);
        Save.Write(Other);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCopy(before, Other));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 260);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784), 251);
        Save.Write(Other);
        var copy = Editor.PreviewCopy(before, Other).Select(1, 2);
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, false, Closed));
        Save.Bytes[^1]++;
        File.WriteAllBytes(Other, Save.Bytes);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCopy(before, Other));
        File.WriteAllBytes(Profile.FilePath, Save.Bytes);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCopy(CurrentHash));
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void InterruptedExportLeavesOnlyTheOriginal()
    {
        Save.SetCharacter(2, "Mira", 2, 20);
        Save.Write(Profile.FilePath);
        var selection = Editor.PreviewCopy(CurrentHash).Select(2, 1);
        Assert.Throws<IOException>(() => Editor.ExportCopy(selection, Destination, true, true, Closed,
            () => throw new IOException("Interrupted")));
        Assert.False(File.Exists(Destination));
        Assert.Equal(selection.Preview.Before, CurrentHash);
        Assert.Empty(Directory.GetFiles(Root.FullName, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void RechecksGameStatusAndRejectsIncompatibleTargets()
    {
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784 + 3 * 2621456), 210);
        Save.Write(Profile.FilePath);
        var current = Editor.PreviewCopy(CurrentHash);
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(current.Select(1, 4), Destination, true, false, Closed));
        int calls = 0;
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(current.Select(1, 3), Destination, true, false,
            () => ++calls == 1 ? GameState.Closed : GameState.Running));
        Assert.Equal(2, calls);
        Assert.Equal(current.Before, CurrentHash);
        Assert.False(File.Exists(Destination));
        Assert.Empty(Directory.GetFiles(Root.FullName, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void PreservesGameFilesAndRejectsAnOutputClaimedDuringExport()
    {
        File.WriteAllText(Profile.FilePath + ".bak", "untouched");
        var selection = Editor.PreviewCopy(CurrentHash).Select(1, 3);
        Assert.Throws<IOException>(() => Editor.ExportCopy(selection, Profile.FilePath, true, false, Closed));
        Assert.Throws<IOException>(() => Editor.ExportCopy(selection, Destination, true, false, Closed,
            () => File.WriteAllText(Destination, "other export")));
        Assert.Equal("other export", File.ReadAllText(Destination));
        Assert.Equal("untouched", File.ReadAllText(Profile.FilePath + ".bak"));
        Assert.Equal(selection.Preview.Before, CurrentHash);
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }

    // Independent absolute offsets. Compare the entire file, including padding,
    // the header, other profiles, regulation and unused bytes of every slot.
    internal static void AssertTransfer(byte[] current, byte[] source, int from, int to, string path)
    {
        var expected = current.ToArray();
        Array.Copy(source, 768 + 2621456 * (from - 1), expected, 768 + 2621456 * (to - 1), 2621456);
        Array.Copy(source, 0x1901D0E + 588 * (from - 1), expected, 0x1901D0E + 588 * (to - 1), 588);
        expected[0x1901D04 + to - 1] = 1;
        MD5.HashData(expected.AsSpan(0x19003B0, 393216), expected.AsSpan(0x19003A0, 16));
        Assert.True(expected.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
    }
}
