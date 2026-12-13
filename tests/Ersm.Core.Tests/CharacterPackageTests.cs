using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class CharacterPackageTests : EditorFixture
{
    private string Package => Path.Combine(Root.FullName, "hero.ersmchar");

    private void Export()
    {
        Save.SetCharacter(10, "星の騎士", 41, 4500);
        Save.Bytes[0x1901D0E + 5880 - 1] = 0x83;
        "unrelated-slot"u8.CopyTo(Save.Bytes.AsSpan(1000));
        Save.Write(Profile.FilePath);
        Editor.ExportPackage(CurrentHash, 10, Package);
    }

    [Fact]
    public void ContainsOnlySelectedSlotAndImportsIntoAFreeSlot()
    {
        Export();
        byte[] bytes = File.ReadAllBytes(Package);
        Assert.Equal(36 + 2621456 + 588 + 32, bytes.Length);
        Assert.True(bytes.AsSpan(36, 2621456).SequenceEqual(Save.Bytes.AsSpan(768 + 9 * 2621456, 2621456)));
        Assert.True(bytes.AsSpan(36 + 2621456, 588).SequenceEqual(Save.Bytes.AsSpan(0x1901D0E + 9 * 588, 588)));
        Assert.Equal(-1, bytes.AsSpan().IndexOf("unrelated-slot"u8));
        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes("Mira")));
        Assert.Throws<IOException>(() => Editor.ExportPackage(CurrentHash, 10, Package));
        var fresh = new SaveEditor(Profile);
        var later = new SampleSave();
        later.SetCharacter(1, "Rowan", 97, 24123);
        later.Write(Profile.FilePath);
        var preview = fresh.PreviewPackage(Package, CurrentHash);
        Assert.Equal("星の騎士", preview.Incoming.Character!.Name);
        Assert.Equal(10, preview.Incoming.Number);
        Assert.Equal(2, preview.SuggestedSlot);
        fresh.ExportCharacter(preview, 2, Destination, true, false, Closed);
        Assert.Equal(preview.Before, Hash(Profile.FilePath));
        Assert.Equal("Rowan", SaveReader.Read(Destination).Slots[0].Character!.Name);
        Assert.Equal(preview.Incoming.Character, SaveReader.Read(Destination).Slots[1].Character);
        var copy = File.ReadAllBytes(Destination);
        Assert.True(copy.AsSpan(768 + 2621456, 2621456).SequenceEqual(bytes.AsSpan(36, 2621456)));
        Assert.True(copy.AsSpan(0x1901D0E + 588, 588).SequenceEqual(bytes.AsSpan(36 + 2621456, 588)));
    }

    [Fact]
    public void RejectsTruncationTrailingDataIncorrectHashesAndMalformedHeaders()
    {
        Export();
        byte[] original = File.ReadAllBytes(Package);
        void Reject(byte[] bad)
        {
            File.WriteAllBytes(Package, bad);
            Assert.Throws<InvalidDataException>(() => Editor.PreviewPackage(Package, CurrentHash));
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
            Assert.Throws<InvalidDataException>(() => Editor.PreviewPackage(Package, CurrentHash));
        }
    }

    [Fact]
    public void RechecksPackageAfterPreviewAndRequiresExplicitReplacement()
    {
        Export();
        var preview = Editor.PreviewPackage(Package, CurrentHash);
        Assert.Throws<InvalidDataException>(() => Editor.ExportCharacter(preview, 1, Destination, false, true, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.ExportCharacter(preview, 1, Destination, true, false, Closed));
        var alternate = Package + ".other";
        Editor.ExportPackage(CurrentHash, 1, alternate);
        var original = File.ReadAllBytes(Package);
        File.Copy(alternate, Package, true);
        Assert.Throws<InvalidDataException>(() => Editor.ExportCharacter(preview, 1, Destination, true, true, Closed));
        Assert.False(File.Exists(Destination));
        File.WriteAllBytes(Package, original);
        Editor.ExportCharacter(preview, 1, Destination, true, true, Closed);
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Equal("星の騎士", SaveReader.Read(Destination).Slots[0].Character!.Name);
        Assert.Equal(4, Root.GetFiles("*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void RejectsEmptyInvalidOrStaleSlots()
    {
        string before = CurrentHash;
        Assert.Throws<InvalidDataException>(() => Editor.ExportPackage(before, 2, Package));
        Assert.Throws<InvalidDataException>(() => Editor.ExportPackage(before, 0, Package));
        Save.SetCharacter(1, "New", 40, 15);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.ExportPackage(before, 1, Package));
        Assert.False(File.Exists(Package));
        Editor.ExportPackage(CurrentHash, 1, Package);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewPackage(Package, before));
    }
}
