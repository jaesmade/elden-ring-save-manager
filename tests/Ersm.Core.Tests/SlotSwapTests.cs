using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class SlotSwapTests : EditorFixture
{
    private SwapPreview Preview(int first, int second)
    {
        var current = SaveReader.ReadWithHash(Profile.FilePath, out string hash);
        return new SwapPreview(Profile.FilePath, current, hash, first, second);
    }

    private int SetUpgradedCharacter()
    {
        // After the game saves the migrated character the container and
        // slot are v260, but the original base version remains v210.
        int owner = Save.SetV251Character(8, olderHistory: true);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 260);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784 + 7 * 2621456), 260);
        return owner;
    }

    [Theory]
    [InlineData(8, 1)]
    [InlineData(5, 8)]
    public void PreservesUpgradedCharacterAndHistoryInEitherDirection(int first, int second)
    {
        SetUpgradedCharacter();
        Save.Write(Profile.FilePath);
        var preview = Preview(first, second);
        Editor.ExportSwap(preview, Destination, true, Closed);
        int target = first == 8 ? second : first;
        var bytes = File.ReadAllBytes(Destination);
        Assert.True(Save.Bytes.AsSpan(768 + 7 * 2621456, 2621456)
            .SequenceEqual(bytes.AsSpan(768 + (target - 1) * 2621456, 2621456)));
        var after = SaveReader.ReadWithHash(Destination, out string hash);
        Assert.Equal(preview.FirstAfter, after.Slots[first - 1]);
        Assert.Equal(preview.SecondAfter, after.Slots[second - 1]);
        var reopened = new SaveEditor(Profile with { FilePath = Destination });
        string reverse = Path.Combine(Root.FullName, "reverse.sl2");
        reopened.ExportSwap(new SwapPreview(Destination, after, hash, second, first), reverse, true, Closed);
        Assert.Equal(preview.Before, Hash(reverse));
        Assert.Equal(preview.Before, CurrentHash);
    }

    [Fact]
    public void RejectsMismatchedUpgradedSlotsDespiteMatchingOwnerBytesInEventData()
    {
        int owner = SetUpgradedCharacter();
        const int start = 784 + 7 * 2621456;
        foreach (int offset in new[] { owner, owner - 12, owner - 8, start + 0x13501, start + 0xA035 + 0x60 })
        {
            Save.Bytes[offset] ^= 1;
            Save.Write(Profile.FilePath);
            var preview = Preview(1, 8);
            Assert.Throws<InvalidDataException>(() => Editor.ExportSwap(preview, Destination, true, Closed));
            Assert.False(File.Exists(Destination));
            Assert.Equal(preview.Before, CurrentHash);
            Save.Bytes[offset] ^= 1;
        }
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
        Editor.ExportSwap(preview, Destination, true, Closed);
        byte[] expected = Save.Bytes.ToArray();
        Array.Copy(Save.Bytes, 768, expected, 768 + 9 * 2621456, 2621456);
        Array.Copy(Save.Bytes, 768 + 9 * 2621456, expected, 768, 2621456);
        Array.Copy(Save.Bytes, 0x1901D0E, expected, 0x1901D0E + 9 * 588, 588);
        Array.Copy(Save.Bytes, 0x1901D0E + 9 * 588, expected, 0x1901D0E, 588);
        MD5.HashData(expected.AsSpan(0x19003B0, 393216), expected.AsSpan(0x19003A0, 16));
        Assert.True(expected.AsSpan().SequenceEqual(File.ReadAllBytes(Destination)));
        Assert.Equal(preview.Before, CurrentHash);
        var reopened = new SaveEditor(Profile with { FilePath = Destination });
        var current = SaveReader.ReadWithHash(Destination, out string hash);
        string reverse = Path.Combine(Root.FullName, "reverse.sl2");
        reopened.ExportSwap(new SwapPreview(Destination, current, hash, 1, 10), reverse, true, Closed);
        Assert.Equal(preview.Before, Hash(reverse));
    }

    [Fact]
    public void MovesCharacterAndPreservesInactiveBytes()
    {
        Save.SetCharacter(2, "Deleted", 10, 20, active: false);
        Save.Write(Profile.FilePath);
        var preview = Preview(1, 2);
        Assert.Null(preview.FirstAfter.Character);
        Editor.ExportSwap(preview, Destination, true, Closed);
        var after = SaveReader.Read(Destination);
        Assert.Null(after.Slots[0].Character);
        Assert.Equal("Mira", after.Slots[1].Character!.Name);
        Assert.True(File.ReadAllBytes(Destination).AsSpan(768, 2621456)
            .SequenceEqual(Save.Bytes.AsSpan(768 + 2621456, 2621456)));
        Assert.Equal(preview.Before, CurrentHash);
    }

    [Fact]
    public void OnlyExportsConfirmedFreshNonemptyPairsToANewFile()
    {
        var preview = Preview(1, 4);
        Assert.Throws<InvalidDataException>(() => Preview(1, 1));
        Assert.Throws<InvalidDataException>(() => Preview(0, 2));
        Assert.Throws<InvalidDataException>(() => Preview(2, 3));
        Assert.Throws<InvalidDataException>(() => Editor.ExportSwap(preview, Destination, false, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.ExportSwap(preview, Destination, true, () => GameState.Unknown));
        Editor.ExportSwap(preview, Destination, true, Closed);
        Assert.Equal("Mira", SaveReader.Read(Destination).Slots[3].Character!.Name);
        Assert.Equal(preview.Before, Hash(Profile.FilePath));
        Assert.Throws<IOException>(() => Editor.ExportSwap(preview, Destination, true, Closed));
        Save.SetCharacter(3, "Later", 75, 4000);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.ExportSwap(preview, Destination + ".sl2", true, Closed));
    }
}
