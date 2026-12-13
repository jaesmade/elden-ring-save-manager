using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class CharacterPackageTests : BackupFixture
{
    private string Package => Path.Combine(Root.FullName, "hero.ersmchar");
    private static GameState Closed() => GameState.Closed;

    private BackupRecord Export()
    {
        Save.SetCharacter(10, "星の騎士", 41, 4500);
        Save.Bytes[0x1901D0E + 5880 - 1] = 0x83;
        "unrelated-slot"u8.CopyTo(Save.Bytes.AsSpan(1000));
        Save.Write(Profile.FilePath);
        var roster = SaveReader.ReadWithHash(Profile.FilePath, out string hash);
        var checkpoint = Store.SaveCheckpoint(hash, roster.Slots[9], "Old save", "private note");
        Store.ExportPackage(checkpoint, Package);
        return checkpoint;
    }

    [Fact]
    public void ContainsOnlySelectedSlotAndRestoresIntoAFreeSlotWithoutOriginalHistory()
    {
        var checkpoint = Export();
        byte[] bytes = File.ReadAllBytes(Package);
        Assert.Equal(36 + 2621456 + 588 + 32, bytes.Length);
        Assert.True(bytes.AsSpan(36, 2621456).SequenceEqual(Save.Bytes.AsSpan(768 + 9 * 2621456, 2621456)));
        Assert.True(bytes.AsSpan(36 + 2621456, 588).SequenceEqual(Save.Bytes.AsSpan(0x1901D0E + 9 * 588, 588)));
        Assert.Equal(-1, bytes.AsSpan().IndexOf("unrelated-slot"u8));
        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes("Mira")));
        Assert.Equal(-1, bytes.AsSpan().IndexOf("private note"u8));
        Assert.Throws<IOException>(() => Store.ExportPackage(checkpoint, Package));
        var fresh = new BackupStore(Profile, Root.CreateSubdirectory("fresh").FullName);
        var later = new SampleSave();
        later.SetCharacter(1, "Rowan", 97, 24123);
        later.Write(Profile.FilePath);
        var preview = fresh.PreviewPackage(Package);
        Assert.Equal("星の騎士", preview.Incoming.Character!.Name);
        Assert.Equal(10, preview.Incoming.Number);
        Assert.Equal(2, preview.SuggestedSlot);
        fresh.ExportCharacter(preview, 2, Destination, true, Closed);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal("Rowan", SaveReader.Read(Destination).Slots[0].Character!.Name);
        Assert.Equal(preview.Incoming.Character, SaveReader.Read(Destination).Slots[1].Character);
        var copy = File.ReadAllBytes(Destination);
        Assert.True(copy.AsSpan(768 + 2621456, 2621456).SequenceEqual(bytes.AsSpan(36, 2621456)));
        Assert.True(copy.AsSpan(0x1901D0E + 588, 588).SequenceEqual(bytes.AsSpan(36 + 2621456, 588)));
        Assert.Empty(fresh.Library().Entries);
    }

    [Fact]
    public void RejectsTruncationTrailingDataIncorrectHashesAndMalformedHeaders()
    {
        Export();
        byte[] original = File.ReadAllBytes(Package);
        void Reject(byte[] bad)
        {
            File.WriteAllBytes(Package, bad);
            Assert.Throws<InvalidDataException>(() => Store.PreviewPackage(Package));
        }
        Reject(original[..^1]);
        Reject([.. original, 0]);
        var changed = original.ToArray();
        changed[^33]++;
        Reject(changed);
        // Rehash malformed metadata and a broken entry to exercise structural checks.
        foreach (int offset in new[] { 0, 8, 12, 16, 24, 28, 32, 36 })
        {
            var invalid = original.ToArray();
            invalid[offset] ^= 0x80;
            SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32), invalid.AsSpan(invalid.Length - 32));
            Reject(invalid);
        }
        Assert.Empty(Store.History().Entries);
    }

    [Fact]
    public void ChecksEmbeddedOwnerAndVersionEvenWhenRehashed()
    {
        Export();
        var original = File.ReadAllBytes(Package);
        foreach (int offset in new[] { 36 + 16, 36 + 16 + 2000070 + 16 })
        {
            var changed = original.ToArray();
            changed[offset]++;
            MD5.HashData(changed.AsSpan(52, 2621440), changed.AsSpan(36, 16));
            SHA256.HashData(changed.AsSpan(0, changed.Length - 32), changed.AsSpan(changed.Length - 32));
            File.WriteAllBytes(Package, changed);
            Assert.Throws<InvalidDataException>(() => Store.PreviewPackage(Package));
        }
    }

    [Fact]
    public void RechecksPackageAfterPreviewAndArchivesAnOccupiedDestination()
    {
        Export();
        var preview = Store.PreviewPackage(Package);
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(preview, 1, Destination, false, Closed));
        var backup = Store.Capture();
        var other = Store.SaveCheckpoint(backup, 1, "Another version");
        var alternate = Package + ".other";
        Store.ExportPackage(other, alternate);
        var original = File.ReadAllBytes(Package);
        File.Copy(alternate, Package, true);
        Assert.Throws<InvalidDataException>(() => Store.ExportCharacter(preview, 1, Destination, true, Closed));
        Assert.False(File.Exists(Destination));
        File.WriteAllBytes(Package, original);
        Store.ExportCharacter(preview, 1, Destination, true, Closed);
        var outgoing = Assert.Single(Restart().Library().Entries, r => r.Id != other.Id && r.Checkpoint!.Slot.Number == 1);
        Assert.Equal("Mira", outgoing.Checkpoint!.Slot.Character!.Name);
        Assert.Equal(preview.Before, outgoing.Sha256);
        Assert.Equal("星の騎士", SaveReader.Read(Destination).Slots[0].Character!.Name);
    }
}
