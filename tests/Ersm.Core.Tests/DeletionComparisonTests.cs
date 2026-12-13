using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class DeletionComparisonTests : BackupFixture
{
    // These deliberately different synthetic cases test the observer only.
    // Neither representation is evidence of how Elden Ring deletes a character.
    [Fact]
    public void DetectsRetainedInactiveDataAndPreservesBothInputs()
    {
        Save.SetCharacter(10, "Mira", 72, 150);
        Save.Write(Profile.FilePath);
        Save.Bytes[0x1901D04 + 9] = 0;
        Save.Write(Destination);
        string before = BackupFiles.Hash(Profile.FilePath), after = BackupFiles.Hash(Destination);
        var diff = DeletionComparison.Compare(Profile.FilePath, Destination, 10);
        Assert.False(diff.LastCharacter);
        Assert.Equal(0, diff.EntryData.ChangedBytes);
        Assert.False(diff.EntryData.AllZeroAfter);
        Assert.Equal(0, diff.EntryChecksum.ChangedBytes);
        Assert.Equal(0, diff.LoadProfile.ChangedBytes);
        Assert.False(diff.LoadProfile.AllZeroAfter);
        Assert.True(diff.GlobalChecksum.ChangedBytes > 0);
        Assert.Equal(0, diff.OtherChangedBytes);
        Assert.Null(diff.FirstOtherOffset);
        Assert.Equal(before, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal(after, BackupFiles.Hash(Destination));
    }

    [Fact]
    public void ReportsClearedLastCharacterAndDetectsChangesOutsideTheSlot()
    {
        Save.Bytes[0x1901D04] = 0;
        Save.Bytes.AsSpan(784, 2621440).Clear();
        Save.Bytes.AsSpan(0x1901D0E, 588).Clear();
        Save.Bytes[767] = 1;
        Save.Bytes[0x1901D0E + 588] = 2;
        Save.Write(Destination);
        var diff = DeletionComparison.Compare(Profile.FilePath, Destination, 1);
        Assert.True(diff.LastCharacter);
        Assert.True(diff.EntryData.AllZeroAfter);
        Assert.Equal(784, diff.EntryData.FirstOffset);
        Assert.True(diff.EntryChecksum.ChangedBytes > 0);
        Assert.True(diff.LoadProfile.AllZeroAfter);
        Assert.Equal(0x1901D0E, diff.LoadProfile.FirstOffset);
        Assert.Equal(2, diff.OtherChangedBytes);
        Assert.Equal(767, diff.FirstOtherOffset);
    }

    [Fact]
    public void RejectsWrongTransitionsCorruptionAndIncompatiblePairs()
    {
        void Reject(int slot) => Assert.Throws<InvalidDataException>(() =>
            DeletionComparison.Compare(Profile.FilePath, Destination, slot));
        Save.Write(Destination);
        Reject(0);
        Reject(11);
        Reject(1);
        Save.Bytes[0x1901D04] = 0;
        Save.Write(Destination);
        Reject(2);
        Save.Bytes[^1]++;
        File.WriteAllBytes(Destination, Save.Bytes);
        Reject(1);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 251);
        Save.Write(Destination);
        Reject(1);
        new SampleSave(Profile.SteamId + 1).Write(Destination);
        Reject(1);
    }
}
