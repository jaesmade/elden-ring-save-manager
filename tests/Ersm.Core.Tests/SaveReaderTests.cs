using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class SaveReaderTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("ersm-test-");
    private const ulong Account = 76561198000000001;
    private string FilePath => Path.Combine(_root.FullName, "sample.sl2");

    [Fact]
    public void ReadsInGameOrderWithoutChangingFile()
    {
        var save = new SampleSave();
        save.SetCharacter(1, "星の騎士", 150, 456789);
        save.SetCharacter(2, "Deleted", 70, 120, active: false);
        save.SetCharacter(3, "星の騎士", 9, 0);
        save.SetCharacter(10, "1234567890ABCDEF", 85, 3600);
        save.Write(FilePath);
        byte[] original = Hash();

        var roster = SaveReader.Read(FilePath, Account);

        Assert.Equal(Account, roster.SteamId);
        Assert.Equal(260u, roster.Version);
        Assert.Equal(Enumerable.Range(1, 10), roster.Slots.Select(s => s.Number));
        Assert.Equal(new Character("星の騎士", 150, TimeSpan.FromSeconds(456789)), roster.Slots[0].Character);
        Assert.Null(roster.Slots[1].Character);
        Assert.Equal(new Character("星の騎士", 9, TimeSpan.Zero), roster.Slots[2].Character);
        Assert.Equal("1234567890ABCDEF", roster.Slots[9].Character?.Name);
        Assert.Equal(3, roster.Slots.Count(s => s.Character != null));
        Assert.Equal(original, Hash());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void HandlesEmptyAndFullSaves(int occupied)
    {
        var save = new SampleSave();
        for (int i = 1; i <= occupied; i++)
            save.SetCharacter(i, $"Hero {i}", (uint)i, 90);
        save.Write(FilePath);

        var roster = SaveReader.Read(FilePath);

        Assert.Equal(10, roster.Slots.Count);
        Assert.Equal(occupied, roster.Slots.Count(s => s.Character != null));
    }

    [Fact]
    public void RefusesWrongAccountAndInvalidActiveFlags()
    {
        var save = new SampleSave();
        save.Write(FilePath);
        Assert.Throws<InvalidDataException>(() => SaveReader.Read(FilePath, Account + 1));
        save.Bytes[0x1901D04] = 2;
        save.Write(FilePath);
        Assert.Throws<InvalidDataException>(() => SaveReader.Read(FilePath));
    }

    [Theory]
    [InlineData(0)]          // BND4
    [InlineData(0xC)]        // Entry count
    [InlineData(0x48)]       // Entry size
    [InlineData(0x190)]      // Profile offset
    [InlineData(0x310)]      // Character
    [InlineData(0x1901D0E)]  // Profile
    [InlineData(0x19603C0)]  // Regulation
    public void RejectsMalformedLayoutOrChecksumMismatch(int offset)
    {
        new SampleSave().Write(FilePath);
        using (var file = File.OpenWrite(FilePath))
        {
            file.Position = offset;
            file.WriteByte(0xAA);
        }
        Assert.Throws<InvalidDataException>(() => SaveReader.Read(FilePath));
    }

    [Fact]
    public void AllowsAConcurrentGameWriterThatSharesReadAccess()
    {
        new SampleSave().Write(FilePath);
        using var game = File.Open(FilePath, FileMode.Open, FileAccess.Write, FileShare.Read);

        Assert.Equal(Account, SaveReader.Read(FilePath).SteamId);
    }

    [Fact]
    public void HandlesTruncatedMissingAndLockedFiles()
    {
        Assert.Throws<FileNotFoundException>(() => SaveReader.Read(FilePath));
        File.WriteAllBytes(FilePath, "BND4"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => SaveReader.Read(FilePath));
        using var locked = File.Open(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.ThrowsAny<IOException>(() => SaveReader.Read(FilePath));
    }

    [Fact]
    public void FindsOnlyStandardSaveFilesInAccountFolders()
    {
        Assert.Empty(SteamProfile.Discover(Path.Combine(_root.FullName, "missing")));
        foreach (string name in new[] { "22", "11", "other", "33" })
        {
            var folder = _root.CreateSubdirectory(name);
            string file = name == "33" ? "ER0000.sl2.bak" : "ER0000.sl2";
            File.WriteAllBytes(Path.Combine(folder.FullName, file), []);
        }
        var profiles = SteamProfile.Discover(_root.FullName);
        Assert.Equal(new ulong[] { 11, 22 }, profiles.Select(p => p.SteamId));
        Assert.All(profiles, p => Assert.True(File.Exists(p.FilePath)));
    }

    private byte[] Hash()
    {
        using var file = File.OpenRead(FilePath);
        return SHA256.HashData(file);
    }

    public void Dispose() => _root.Delete(recursive: true);

    // Synthetic PC container with absolute offsets independent of the parser.
    // Only the load-screen fields needed by these tests are populated.
    private sealed class SampleSave
    {
        public byte[] Bytes { get; } = new byte[28_967_888];

        public SampleSave()
        {
            "BND4"u8.CopyTo(Bytes);
            Bytes[12] = 12;
            Bytes[16] = 64;
            Bytes[32] = 32;
            WriteUInt64LittleEndian(Bytes.AsSpan(40), 768);
            WriteUInt32LittleEndian(Bytes.AsSpan(0x19003B0), 260);
            WriteUInt64LittleEndian(Bytes.AsSpan(0x19003B4), Account);
        }

        public void SetCharacter(int slot, string name, uint level, uint seconds, bool active = true)
        {
            Bytes[0x1901D04 + slot - 1] = (byte)(active ? 1 : 0);
            var profile = Bytes.AsSpan(0x1901D0E + 588 * (slot - 1), 588);
            Encoding.Unicode.GetBytes(name, profile);
            WriteUInt32LittleEndian(profile[34..], level);
            WriteUInt32LittleEndian(profile[38..], seconds);
        }

        public void Write(string path)
        {
            int offset = 768;
            for (int i = 0; i < 12; i++)
            {
                int length = i switch { 10 => 393232, 11 => 2359328, _ => 2621456 };
                WriteInt64LittleEndian(Bytes.AsSpan(72 + i * 32), length);
                WriteInt32LittleEndian(Bytes.AsSpan(80 + i * 32), offset);
                MD5.HashData(Bytes.AsSpan(offset + 16, length - 16), Bytes.AsSpan(offset, 16));
                offset += length;
            }
            File.WriteAllBytes(path, Bytes);
        }
    }
}
