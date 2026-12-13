using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.Tests.CharacterTransferTests;

namespace Ersm.Core.Tests;

public sealed class DirectCopyTests : BackupFixture
{
    private string Other => Path.Combine(Root.FullName, "other.sl2.bak");
    private string CurrentHash => BackupFiles.Hash(Profile.FilePath);
    private static GameState Closed() => GameState.Closed;

    [Fact]
    public void DuplicatesThirdSlotIntoSeventhWithoutAnIncomingCheckpoint()
    {
        for (int n = 2; n <= 7; n++) Save.SetCharacter(n, "Mira", (uint)n, 300, active: n != 7);
        Save.Bytes[768 + 2621456 * 3 - 1] = 65;
        Save.Bytes[0x1901D0E + 588 * 3 - 1] = 74;
        Save.Write(Profile.FilePath);
        var preview = Store.PreviewCopy(CurrentHash);
        Assert.Equal(7, preview.SuggestedSlot);
        Assert.Throws<InvalidDataException>(() => preview.Select(7, 8));
        Assert.Throws<InvalidDataException>(() => preview.Select(3, 3));
        Assert.Throws<InvalidDataException>(() => Store.PreviewCopy(CurrentHash, Profile.FilePath).Select(3, 3));
        Assert.Throws<InvalidDataException>(() => preview.Select(0, 7));
        Assert.Throws<InvalidDataException>(() => preview.Select(3, 11));
        var copy = preview.Select(3, 7);
        Assert.False(copy.ReplacesCharacter);
        Assert.Null(preview.Current.Slots[6].Character);
        Assert.Equal(copy.Incoming.Character, copy.After.Slots[6].Character);
        Store.ExportCopy(copy, Destination, true, false, Closed);
        Assert.Equal(copy.After.Slots, SaveReader.Read(Destination).Slots);
        AssertTransfer(Save.Bytes, Save.Bytes, 3, 7, Destination);
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Empty(Store.Library().Entries);
        Assert.Equal(preview.Before, Assert.Single(Store.History().Entries).Record.Sha256);
    }

    [Fact]
    public void ReplacesMatchingSlotAcrossSavesAndRecoversTheDisplacedCharacter()
    {
        for (int n = 2; n <= 10; n++) Save.SetCharacter(n, "Mira", (uint)n, 180);
        Save.Write(Profile.FilePath);
        var other = new SampleSave();
        other.SetCharacter(3, "Mira", 55, 360);
        other.SetCharacter(5, "Someone else", 1, 2);
        other.Write(Other);
        var preview = Store.PreviewCopy(CurrentHash, Other);
        Assert.Null(preview.SuggestedSlot);
        Assert.Equal(File.GetLastWriteTime(Other), preview.SourceModified);
        var copy = preview.Select(3, 3);
        Assert.True(copy.ReplacesCharacter);
        Assert.Throws<InvalidDataException>(() => Store.ExportCopy(copy, Destination, false, true, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ExportCopy(copy, Destination, true, false, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ExportCopy(copy, Destination, true, true, () => GameState.Unknown));
        Assert.Throws<IOException>(() => Store.ExportCopy(copy, Other, true, true, Closed));
        Assert.Empty(Store.History().Entries);
        Assert.Empty(Store.Library().Entries);
        Assert.False(File.Exists(Destination));
        Store.ExportCopy(copy, Destination, true, true, Closed);
        AssertTransfer(Save.Bytes, other.Bytes, 3, 3, Destination);
        Assert.Equal(preview.SourceHash, BackupFiles.Hash(Other));
        Assert.Equal(preview.Before, CurrentHash);
        var restarted = Restart();
        var displaced = Assert.Single(restarted.Library().Entries);
        Assert.Equal(copy.Target, displaced.Checkpoint!.Slot);
        Assert.Equal(preview.Before, displaced.Sha256);

        // Simulate installing the exported copy in this disposable profile only.
        File.Copy(Destination, Profile.FilePath, overwrite: true);
        string recovered = Path.Combine(Root.FullName, "recovered.sl2");
        restarted.ExportCharacter(restarted.PreviewCharacter(displaced), 3, recovered, true, Closed);
        Assert.Equal(preview.Before, BackupFiles.Hash(recovered));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsChangesToEitherInputBeforeAndDuringExport(bool source)
    {
        Save.Write(Other);
        var preview = Store.PreviewCopy(CurrentHash, Other);
        var copy = preview.Select(1, 2);
        Assert.Throws<InvalidDataException>(() => Store.ExportCopy(copy, Destination, true, false, Closed, step =>
        {
            Assert.Equal(RecoveryStep.Staged, step);
            Save.SetCharacter(9, "New", 9, 99);
            Save.Write(source ? Other : Profile.FilePath);
        }));
        Assert.Throws<InvalidDataException>(() => Store.ExportCopy(copy, Destination, true, false, Closed));
        if (!source) Assert.Throws<InvalidDataException>(() => Store.PreviewCopy(preview.Before));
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
        Assert.Throws<InvalidDataException>(() => Store.PreviewCopy(before, Other));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 251);
        Save.Write(Other);
        Assert.Throws<InvalidDataException>(() => Store.PreviewCopy(before, Other));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 260);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784), 251);
        Save.Write(Other);
        var copy = Store.PreviewCopy(before, Other).Select(1, 2);
        Assert.Throws<InvalidDataException>(() => Store.ExportCopy(copy, Destination, true, false, Closed));
        Save.Bytes[^1]++;
        File.WriteAllBytes(Other, Save.Bytes);
        Assert.Throws<InvalidDataException>(() => Store.PreviewCopy(before, Other));
        File.WriteAllBytes(Profile.FilePath, Save.Bytes);
        Assert.Throws<InvalidDataException>(() => Store.PreviewCopy(CurrentHash));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Store.History().Entries);
    }

    [Fact]
    public void InterruptedExportLeavesProtectionAndNoPublishedCopy()
    {
        Save.SetCharacter(2, "Mira", 2, 20);
        Save.Write(Profile.FilePath);
        var selection = Store.PreviewCopy(CurrentHash).Select(2, 1);
        Assert.Throws<IOException>(() => Store.ExportCopy(selection, Destination, true, true, Closed,
            _ => throw new IOException("Interrupted")));
        Assert.False(File.Exists(Destination));
        Assert.Equal(selection.Preview.Before, CurrentHash);
        Assert.Equal(selection.Target, Assert.Single(Restart().Library().Entries).Checkpoint!.Slot);
        Assert.Empty(Directory.GetFiles(Root.FullName, "*.tmp", SearchOption.AllDirectories));
    }
}
