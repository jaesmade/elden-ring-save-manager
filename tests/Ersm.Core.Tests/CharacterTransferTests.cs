using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class CharacterTransferTests : BackupFixture
{
    private static GameState Closed() => GameState.Closed;

    private BackupRecord Checkpoint(int number = 1)
    {
        Save.Write(Profile.FilePath);
        var roster = SaveReader.ReadWithHash(Profile.FilePath, out var hash);
        return Store.SaveCheckpoint(hash, roster.Slots[number - 1], "Before the boss");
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

    [Fact]
    public void RestoresOnlyMiraAndRecoversHerOutgoingVersionAfterFurtherPlay()
    {
        Save.SetCharacter(3, "Mira", 128, 291840);
        Save.SetCharacter(7, "Rowan", 100, 3000);
        Save.Bytes[0x1901D0E + 3 * 588 - 1] = 121;
        var old = Checkpoint(3);
        var original = Save.Bytes.ToArray();
        Save.SetCharacter(3, "Mira", 142, 335520);
        Save.SetCharacter(7, "Rowan", 110, 3700);
        Save.Bytes[0x1900800] = 11;
        Save.Bytes[0x19603D0] = 22;
        Save.Bytes[0x300 + 7 * 2621456 - 1] = 33;
        Save.Write(Profile.FilePath);
        var preview = Store.PreviewCharacter(old);
        Assert.Equal(142u, preview.Current.Slots[2].Character!.Level);
        Store.ReplaceCharacterDisposable(preview, 3, true, Closed);
        AssertTransfer(Save.Bytes, original, 3, 3, Profile.FilePath);
        var restarted = Restart();
        Assert.Equal(RecoveryState.Applied, restarted.InspectRecovery());
        var outgoing = Assert.Single(restarted.Library().Entries, r => r.Id != old.Id);
        Assert.Equal(preview.Before, outgoing.Sha256);
        Assert.Equal(142u, outgoing.Checkpoint!.Slot.Character!.Level);
        var later = new SampleSave();
        File.ReadAllBytes(Profile.FilePath).CopyTo(later.Bytes, 0);
        later.SetCharacter(7, "Rowan", 111, 4200);
        later.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => restarted.PreviewUndo());
        restarted.ReplaceCharacterDisposable(restarted.PreviewCharacter(outgoing), 3, true, Closed);
        AssertTransfer(later.Bytes, Save.Bytes, 3, 3, Profile.FilePath);
        Assert.Equal(111u, SaveReader.Read(Profile.FilePath).Slots[6].Character!.Level);
    }

    [Fact]
    public void DuplicatesIntoFirstInactiveSlotAcrossRestartAndSupportsExactUndo()
    {
        Save.SetCharacter(2, "Deleted", 15, 600, active: false);
        Save.SetCharacter(10, "夜", 40, 6000);
        Save.Bytes[0x1901D0E + 5880 - 1] = 89;
        var preview = Store.PreviewCharacter(Checkpoint(10));
        Assert.Equal(2, preview.SuggestedSlot);
        Assert.Throws<IOException>(() => Store.ReplaceCharacterDisposable(preview, 2, true, Closed, step =>
        {
            if (step == RecoveryStep.Replaced) throw new IOException("Stopped");
        }));
        AssertTransfer(Save.Bytes, Save.Bytes, 10, 2, Profile.FilePath);
        Assert.Single(Store.Library().Entries);
        var restarted = Restart();
        restarted.ReplaceDisposable(restarted.PreviewUndo(), true, Closed, undo: true);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
    }

    [Fact]
    public void FullRosterRequiresExplicitSlotAndConfirmationBeforeCreatingANewCopy()
    {
        for (int n = 2; n <= 10; n++) Save.SetCharacter(n, "Rowan", (uint)n, 10);
        var preview = Store.PreviewCharacter(Checkpoint());
        Assert.Null(preview.SuggestedSlot);
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(preview, 0, Destination, true, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(preview, 10, Destination, false, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(preview, 10, Destination, true, () => GameState.Unknown));
        Assert.Throws<IOException>(() => Store.ExportCharacter(preview, 10, Profile.FilePath + ".copy", true, Closed));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Store.History().Entries);
        Assert.Single(Store.Library().Entries);
        Store.ExportCharacter(preview, 10, Destination, true, Closed);
        AssertTransfer(Save.Bytes, Save.Bytes, 1, 10, Destination);
        Assert.Throws<IOException>(() => Store.ExportCharacter(preview, 2, Destination, true, Closed));
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal(2, Store.Library().Entries.Count);
        Assert.Equal(RecoveryState.None, Store.InspectRecovery());
    }

    [Fact]
    public void RejectsIncompatibleSourcesEvenWithCorrectChecksums()
    {
        var original = Checkpoint();
        Assert.Throws<InvalidDataException>(() => Store.PreviewCharacter(original with { SteamId = 42 }));
        Assert.Throws<InvalidDataException>(() => Store.PreviewCharacter(Store.Capture()));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784), 251);
        var oldSlot = Checkpoint();
        Assert.Throws<InvalidDataException>(() => Store.PreviewCharacter(oldSlot));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784), 260);
        Save.Bytes[784 + 2000007 + 16]++;
        var foreign = Checkpoint();
        Assert.Throws<InvalidDataException>(() => Store.PreviewCharacter(foreign));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 251);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.PreviewCharacter(original));
    }

    [Fact]
    public void MissingOutgoingCheckpointStopsReplacementEvenAfterStaging()
    {
        Save.SetCharacter(4, "Luna", 14, 92);
        var preview = Store.PreviewCharacter(Checkpoint());
        Assert.ThrowsAny<IOException>(() => Store.ReplaceCharacterDisposable(preview, 4, true, Closed, step =>
        {
            if (step != RecoveryStep.Staged) return;
            var outgoing = Assert.Single(Store.Library().Entries, r => r.Id != preview.Source.Id);
            File.Delete(Path.Combine(AccountFolder, "records", $"{outgoing.Id:N}.json"));
        }));
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal(RecoveryState.None, Store.InspectRecovery());
    }

    [Fact]
    public void ChangedSourceAfterPreviewCannotCreateACopy()
    {
        var preview = Store.PreviewCharacter(Checkpoint());
        var changed = preview with { Source = preview.Source with { Sha256 = new string('0', 64) } };
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(changed, 2, Destination, true, Closed));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Store.History().Entries);
    }

    [Fact]
    public void RefusesStalePreviewBadDestinationSlotAndGameRestart()
    {
        var original = Checkpoint();
        var stale = Store.PreviewCharacter(original);
        Save.SetCharacter(4, "New", 30, 120);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784 + 3 * 2621456), 210);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(stale, 3, Destination, true, Closed));
        var current = Store.PreviewCharacter(original);
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(current, 4, Destination, true, Closed));
        int calls = 0;
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(current, 3, Destination, true,
            () => ++calls == 1 ? GameState.Closed : GameState.Running));
        Assert.Equal(2, calls);
        Assert.Equal(current.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Directory.GetFiles(Root.FullName, "*.tmp", SearchOption.AllDirectories));
    }
}
