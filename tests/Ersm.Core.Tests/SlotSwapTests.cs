using System.Security.Cryptography;

namespace Ersm.Core.Tests;

public sealed class SlotSwapTests : BackupFixture
{
    private static GameState Closed() => GameState.Closed;

    private SwapPreview Preview(int first, int second)
    {
        var current = SaveReader.ReadWithHash(Profile.FilePath, out string hash);
        return new SwapPreview(Profile.FilePath, current, hash, first, second);
    }

    [Fact]
    public void SwapsBothCompleteSlotsWithIdenticalNamesAndReversesExactly()
    {
        Save.SetCharacter(10, "Mira", 15, 5432);
        Save.SetCharacter(5, "Rowan", 101, 121);
        Save.Bytes[0x1901D0E + 587] = 0xBE;
        Save.Bytes[0x19003A0 - 1] = 0xAF;
        Save.Bytes[0x1960480] = 0x93;
        Save.Write(Profile.FilePath);
        var preview = Preview(10, 1);
        Assert.Equal(128u, preview.FirstAfter.Character!.Level);
        Assert.Equal(15u, preview.SecondAfter.Character!.Level);
        Store.ReplaceSwapDisposable(preview, true, Closed);
        byte[] expected = Save.Bytes.ToArray();
        Array.Copy(Save.Bytes, 768, expected, 768 + 9 * 2621456, 2621456);
        Array.Copy(Save.Bytes, 768 + 9 * 2621456, expected, 768, 2621456);
        Array.Copy(Save.Bytes, 0x1901D0E, expected, 0x1901D0E + 9 * 588, 588);
        Array.Copy(Save.Bytes, 0x1901D0E + 9 * 588, expected, 0x1901D0E, 588);
        MD5.HashData(expected.AsSpan(0x19003B0, 393216), expected.AsSpan(0x19003A0, 16));
        Assert.True(expected.AsSpan().SequenceEqual(File.ReadAllBytes(Profile.FilePath)));
        Assert.Single(Store.History().Entries);
        Assert.Equal(preview.Before, Restart().PreviewUndo().Source.Sha256);
        Restart().ReplaceSwapDisposable(Preview(1, 10), true, Closed);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
    }

    [Fact]
    public void PreservesInactiveBytesAndUndoesBothSidesAsOneOperation()
    {
        Save.SetCharacter(2, "Deleted", 10, 20, active: false);
        Save.Write(Profile.FilePath);
        var preview = Preview(1, 2);
        Assert.Null(preview.FirstAfter.Character);
        Store.ReplaceSwapDisposable(preview, true, Closed);
        var after = SaveReader.Read(Profile.FilePath);
        Assert.Null(after.Slots[0].Character);
        Assert.Equal("Mira", after.Slots[1].Character!.Name);
        var restarted = Restart();
        restarted.ReplaceDisposable(restarted.PreviewUndo(), true, Closed, undo: true);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Throws<InvalidDataException>(() => restarted.PreviewUndo());
    }

    [Fact]
    public void OnlyExportsConfirmedFreshNonemptyPairsToANewFile()
    {
        var preview = Preview(1, 4);
        Assert.Throws<InvalidDataException>(() => Preview(1, 1));
        Assert.Throws<InvalidDataException>(() => Preview(0, 2));
        Assert.Throws<InvalidDataException>(() => Preview(2, 3));
        Assert.Throws<InvalidDataException>(() => Store.ExportSwap(preview, Destination, false, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ExportSwap(preview, Destination, true, () => GameState.Unknown));
        Assert.Empty(Store.History().Entries);
        Store.ExportSwap(preview, Destination, true, Closed);
        Assert.Equal("Mira", SaveReader.Read(Destination).Slots[3].Character!.Name);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal(RecoveryState.None, Store.InspectRecovery());
        Assert.Throws<IOException>(() => Store.ExportSwap(preview, Destination, true, Closed));
        Save.SetCharacter(3, "Later", 75, 4000);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.ReplaceSwapDisposable(preview, true, Closed));
    }
}
