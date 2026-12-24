using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

public sealed class NativeGenerationTests
{
    private const ulong Owner = 76561198000000001;
    private static readonly byte[] Header = Enumerable.Range(0, 16).Select(i => (byte)i).ToArray();

    // Reference digests were calculated independently from in-game entries
    // plus profiles. Replace both names with "Test", playtime with zero, owner
    // and random words with the fixtures above. Clear inactive item history
    // and bytes after the last player checksum. Exclude the entry MD5.
    [Theory]
    [InlineData(0, 0x21613F, "114C6DC3F1BC3E2191772C447A0326298414F671A73033114C273C6299B1FBFA")]
    [InlineData(1, 0x216147, "AEAAD6F69C12AF3996E743212F74F2BBBAD4341EF3CEF8C8D0259CF69C0AA6E5")]
    [InlineData(3, 0x216154, "F455342720E9529A2E6629586071F2410F0510AFC779BB38966EC46D095616CE")]
    [InlineData(7, 0x216159, "5C5D7F101EF006ACC3FEB9355DB3AA37970A96BB951A90AC954E5290FCAAC6A2")]
    [InlineData(9, 0x21613F, "47AFC5F3B682CDA568C7D3D12FB22EEC567E763E6C7DB659E7FBAB9FCBF17FB6")]
    public void ReproducesNormalizedGameStart(byte id, int tail, string expected)
    {
        var option = V260CreationOption.All.Single(o => o.ClassId == id && o.Body == 1
            && o.Draft.Appearance == "Warrior" && o.Draft.Age == (id == 3 ? "Aged" : "Young"));
        var payload = V260NativeStart.Build(option, 2, "Test", Owner, Header);
        var data = payload.Entry.AsSpan(16);
        Assert.True(payload.Entry.AsSpan(0, 16).SequenceEqual(MD5.HashData(data)));
        Assert.Equal(Owner, ReadUInt64LittleEndian(data[(tail + 16)..]));
        Assert.Equal(0x01010101u, ReadUInt32LittleEndian(data[(tail + 56)..]));
        Assert.False(data[(tail + 150)..].ContainsAnyExcept((byte)0));
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        digest.AppendData(data);
        digest.AppendData(payload.Profile);
        Assert.Equal(expected, Convert.ToHexString(digest.GetHashAndReset()));
    }

    [Fact]
    public void BuildsEveryAllowedCombinationWithoutFiles()
    {
        var starts = CreationTemplate.NativeStarts(Owner);
        Assert.Equal(22, starts.Select(t => t.Options).Distinct().Count());
        Assert.Equal(18, starts.Count(t => t.Options.Origin.Name == "Vagabond"));
        foreach (var start in starts)
        {
            Assert.True(start.IsNative);
            Assert.Null(start.FilePath);
            var payload = start.Create(10, "12345678901234🐺", Owner, Header);
            Assert.Equal(new Character("12345678901234🐺", (uint)start.Options.Origin.Level, TimeSpan.Zero),
                SaveReader.ReadCharacter(payload.Profile));
            Assert.True(payload.Entry.AsSpan(32, 16).SequenceEqual(Header));
            Assert.Equal(10, payload.Slot.Number);
            Assert.Equal(payload.Slot.Character, SaveReader.ReadCharacter(payload.Profile));
            var face = V260Appearance.FromDraft(start.Options)!;
            Assert.True(face.ProfileFace.SequenceEqual(payload.Profile.AsSpan(58, 288)));
        }
    }

    [Fact]
    public void WarriorShowsTheGoldenSeedRecordedInBothCopiesOfTheStart()
    {
        var warrior = CreationTemplate.NativeStarts(Owner).Single(t => t.Options.Origin.Name == "Warrior");
        Assert.Equal("Golden Seed", warrior.Options.Keepsake);
        var payload = warrior.Create(2, "Seed", Owner, Header);
        var data = payload.Entry.AsSpan(16);
        var player = data[CreationComparison.PlayerOffset(data)..];
        Assert.Equal(3, player[0xBB]);
        Assert.Equal(3, payload.Profile[0x244]);
        var item = player[(0x3A8 + 12 * 12)..];
        Assert.Equal(0xB000271Au, ReadUInt32LittleEndian(item));
        Assert.Equal(1u, ReadUInt32LittleEndian(item[4..]));
    }

    [Fact]
    public void RejectsUntestedInputs()
    {
        var option = V260CreationOption.All[0];
        Assert.Throws<InvalidDataException>(() => V260NativeStart.Build(option with { Gift = 3 }, 1, "A", Owner, Header));
        Assert.Throws<InvalidDataException>(() => V260NativeStart.Build(option with { Voice = 2 }, 1, "A", Owner, Header));
        Assert.Throws<InvalidDataException>(() => V260NativeStart.Build(option, 1, "A", 0, Header));
        Assert.Throws<InvalidDataException>(() => V260NativeStart.Build(option, 0, "A", Owner, Header));
        Assert.Throws<InvalidDataException>(() => V260NativeStart.Build(option, 1, "A", Owner, Header[..15]));
        Assert.Throws<InvalidDataException>(() => V260NativeStart.Build(option, 1, "A\0B", Owner, Header));
    }
}

[Collection("Steam profile edits")]
public sealed class NativeCreationTests : EditorFixture
{
    [Fact]
    public void AppliesTheSameNativeCharacterAsTheReviewedExport()
    {
        var editor = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        var before = CurrentHash;
        var option = CreationTemplate.NativeStarts(Profile.SteamId).First();
        var preview = editor.PreviewCreation(before, 10, option, "雪");
        var second = editor.PreviewCreation(before, 10, option, "雪");
        var entry = preview.CreatePayload().Entry;
        Assert.False(entry.AsSpan(32, 16).SequenceEqual(second.CreatePayload().Entry.AsSpan(32, 16)));
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, null, true, Closed));
        Assert.Throws<InvalidDataException>(() => editor.WriteCreation(preview, null, false, Closed));
        Assert.Throws<InvalidDataException>(() => editor.WriteCreation(preview, Destination, false, Closed));
        editor.WriteCreation(preview, Destination, true, Closed);
        Assert.Equal(before, CurrentHash);
        Assert.Equal(0, CreationComparison.VerifyRoster(Profile.FilePath, Destination, 10));
        Assert.Equal(preview.Proposed.Slots, SaveReader.Read(Destination).Slots);
        Assert.True(entry.AsSpan().SequenceEqual(File.ReadAllBytes(Destination).AsSpan(Entry(10), CharacterSize)));
        Assert.Throws<IOException>(() => editor.ExportCreation(preview, Destination, true));
        string backup = Profile.FilePath + ".bak";
        File.WriteAllText(backup, "game-owned");
        editor.WriteCreation(preview, null, true, Closed);
        Assert.Equal(Hash(Destination), CurrentHash);
        Assert.Equal(preview.Proposed.Slots, SaveReader.Read(Profile.FilePath).Slots);
        Assert.Equal("game-owned", File.ReadAllText(backup));
        Assert.Throws<InvalidDataException>(() => editor.WriteCreation(second, null, true, Closed));
        Assert.Empty(Root.GetFiles("*.previous", SearchOption.AllDirectories));
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void RefusesNativeSteamWriteIfGameStartsOrSaveChangesDuringStaging()
    {
        var steam = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        string before = CurrentHash;
        var preview = steam.PreviewCreation(before, 2, CreationTemplate.NativeStarts(Profile.SteamId).Last(), "A");
        int checks = 0;
        Assert.Throws<InvalidDataException>(() => steam.WriteCreation(preview, null, true,
            () => ++checks == 1 ? GameState.Closed : GameState.Running));
        Assert.Equal(before, CurrentHash);
        Assert.Throws<InvalidDataException>(() => steam.WriteCreation(preview, null, true, Closed, () =>
        {
            Save.SetCharacter(2, "New arrival", 12, 61);
            Save.Write(Profile.FilePath);
        }));
        Assert.Equal("New arrival", SaveReader.Read(Profile.FilePath).Slots[1].Character!.Name);
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void RefusesOccupiedStaleOrForeignTargets()
    {
        string before = CurrentHash;
        var option = CreationTemplate.NativeStarts(Profile.SteamId).Last();
        var other = CreationTemplate.NativeStarts(Profile.SteamId + 1).Last();
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCreation(before, 1, option, "A"));
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCreation(before, 2, other, "A"));
        var preview = Editor.PreviewCreation(before, 2, option, "A");
        Save.SetCharacter(2, "Occupied", 7, 3);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, Destination, true, Closed));
        Assert.False(File.Exists(Destination));
    }
}
