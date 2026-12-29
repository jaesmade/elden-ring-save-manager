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
        var option = V260CreationOption.All.Single(o => o.ClassId == id && o.Body == 1 && o.Gift == (id == 1 ? 3 : 0)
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
        Assert.Equal(38, starts.Select(t => t.Options).Distinct().Count());
        Assert.Equal(12, starts.Select(t => t.Options.Origin).Distinct().Count());
        Assert.Equal(27, starts.Count(t => t.Options.Origin.Name == "Vagabond"));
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
    public void RejectsDamagedAstrologerSpellReferences()
    {
        var option = Assert.Single(V260CreationOption.All, o => o.ClassId == 4);
        var payload = V260NativeStart.Build(option, 2, "Test", Owner, Header);
        int player = 16 + CreationComparison.PlayerOffset(payload.Entry.AsSpan(16));
        foreach (int offset in new[] { 0x438, 0x444, 0x93B4, 0x93BC, 0x9424 })
        {
            payload.Entry[player + offset] ^= 1;
            Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(
                payload.Entry.AsSpan(16), payload.Profile, StartCheck.World));
            payload.Entry[player + offset] ^= 1;
        }
    }

    [Fact]
    public void NewClassChoicesAreLimitedToTheCapturedSettings()
    {
        var starts = CreationTemplate.NativeStarts(Owner);
        foreach (string name in new[] { "Hero", "Astrologer", "Prophet", "Prisoner", "Confessor", "Idus Knight", "Heavy Knight" })
        {
            var draft = Assert.Single(starts, t => t.Options.Origin.Name == name).Options;
            Assert.Equal(("Type A", "Warrior", "Young", "None"), (draft.Body, draft.Appearance, draft.Age, draft.Keepsake));
        }
    }

    // Reference profiles and player data through the final player checksum
    // from the seven fresh class captures. Omit the variable item table and
    // normalize its references, both names, time, inactive history and owner.
    [Theory]
    [InlineData(2, "46B3CCBC3960BAC20FCB1B1592C7C7D6CECF412B8B665A4C5871194FD6C54332")]
    [InlineData(4, "22DC3E827CF0E7C89B01088AA2C31F2339A320801EC40CC14594924AEFD323B0")]
    [InlineData(5, "3B61C5C1446FD1A1F3E8AF49358103C39A1525B673719C2D86AC14D0B800BE6A")]
    [InlineData(8, "A4845B86C427B079BBCA00B5EF0FC16259FB19334A11B95D68DC3F28C4F7ED60")]
    [InlineData(6, "88033D7E21E06640BFDC4EB18F67C3A14700BA1AAD0329F967D495F769D54E20")]
    [InlineData(10, "1630E42205CD743FB688FC4EDB6F3439CCB1EB4D5BCDD9E49DBAD7CF23C3D1DB")]
    [InlineData(11, "AF40607813096D288A99A6275472704030340F23A86716B2E40E3DEF9D53C4AC")]
    public void ReproducesNewClassStart(byte id, string expected)
    {
        var option = Assert.Single(V260CreationOption.All, o => o.ClassId == id);
        var payload = V260NativeStart.Build(option, 2, "Test", Owner, Header);
        var data = payload.Entry.AsSpan(16);
        int cursor = CreationComparison.PlayerOffset(data);
        var player = data[cursor..];
        payload.Profile.AsSpan(0, 32).Clear();
        player.Slice(0x94, 32).Clear();
        int n = 2;
        foreach (int slot in new[] { 0, 1, 2, 3, 4, 5, 12, 13, 14, 15 })
        {
            player.Slice(0x34C + 4 * slot, 4).Clear();
            player.Slice(0x3A8 + 12 * n++, 4).Clear();
        }
        const int tail = 0x21613F;
        data.Slice(tail + 16, 8).Clear();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(payload.Profile);
        hash.AppendData(data[cursor..(tail + 150)]);
        Assert.Equal(expected, Convert.ToHexString(hash.GetHashAndReset()));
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

    // Independent digests from the ten in-game Vagabonds. Normalize names,
    // playtime and the ten variable equipment handles in both lists.
    [Theory]
    [InlineData(0, "CB407CC5B18EC2FB7E7BBFCCD324D9E20279C5013164EAA3CCF1A443CDA87DB4")]
    [InlineData(1, "6AF2AAEE248817524CBA17768A5444D2E074134C9629556D0B0F92CCDE7F1E35")]
    [InlineData(2, "197A09331F7F6C8C67F8C84B0C5DE9C19AE40F082AAC8E54BB8D583EDE045476")]
    [InlineData(3, "D9CF9F73981657A8FEBFE31A22B8D0FF12F25B229C739E7A96F24E8884C08C86")]
    [InlineData(4, "0AE6A14712D4515DBDD60BAA20B9A4FCBDAE5B70F09D5EC587DE77DB637BB9E9")]
    [InlineData(5, "385DFFF773826C1C4B1CEE5AFAD3FA0CDF7B2E9A6C47DCCD6E2F2D3368804BE3")]
    [InlineData(6, "8935418DD269E947ADA2033336C0702FA6A447538DE9B0EBA0ED78C52184950A")]
    [InlineData(7, "B43E8D2A54DB4E73455E5597CF3E3CAC4EAB2B2973DEF2F3DE5C7C27CDA8F3B9")]
    [InlineData(8, "652BEEFDECDF15CA2898DACC08A1F2144BEBC6368B11673857775A0FEE8D8E71")]
    [InlineData(9, "84F9E9F253D151CAA0EF68A40C9653F7A11290AD2F03DF0544B5AC0FC2A4D6ED")]
    public void ReproducesVagabondKeepsake(byte code, string expected)
    {
        var option = V260CreationOption.All.Single(o => o.ClassId == 0 && o.Body == 1 && o.Gift == code
            && o.Draft.Appearance == "Warrior" && o.Draft.Age == "Young");
        var payload = V260NativeStart.Build(option, 1, "Test", Owner, Header);
        var data = payload.Entry.AsSpan(16);
        var player = data[CreationComparison.PlayerOffset(data)..];
        payload.Profile.AsSpan(0, 32).Clear();
        player.Slice(0x94, 32).Clear();
        int n = 2;
        foreach (int slot in new[] { 0, 1, 2, 3, 4, 5, 12, 13, 14, 15 })
        {
            player.Slice(0x34C + 4 * slot, 4).Clear();
            player.Slice(0x3A8 + 12 * n++, 4).Clear();
        }
        int face = 0x94D0 + ReadInt32LittleEndian(player[0x94CC..]) * 8 + 0xAC;
        int menu = face + 288 + 11 + 0x6010 + 0x108;
        var history = player[(menu + 0x10B1)..];
        var world = history[0x1B588..];
        Assert.Equal(code == 5 ? 0xC0 : 0, world[0x425 + 0x4AB]);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(payload.Profile);
        hash.AppendData(player[..menu]);
        hash.AppendData(history[..(8 + 8 * ReadInt32LittleEndian(history))]);
        hash.AppendData(world.Slice(V260StartingWorld.Size + 0x6A, 44));
        Assert.Equal(expected, Convert.ToHexString(hash.GetHashAndReset()));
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
    public void RevealMapClearsTheWholeGridWithoutChangingGraces()
    {
        var editor = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        var option = CreationTemplate.NativeStarts(Profile.SteamId).First();
        var normal = editor.PreviewCreation(CurrentHash, 10, option, "Map");
        Assert.False(normal.ExportOnly);
        var preview = editor.PreviewCreation(CurrentHash, 10, option, "Map", revealMap: true);
        Assert.True(preview.ExportOnly);
        Assert.Throws<InvalidDataException>(() => editor.WriteCreation(preview, null, true, Closed));
        editor.WriteCreation(preview, Destination, true, Closed);
        Assert.Equal(preview.Before, CurrentHash);
        var saved = new SaveEditor(new SteamProfile(Profile.SteamId, Destination))
            .PreviewCharacterEdit(Hash(Destination), 10);
        Assert.Equal(48, saved.Maps.Count);
        Assert.All(saved.Maps, m => Assert.True(m.Revealed));
        var original = normal.CreatePayload().Entry;
        Assert.Equal(Grace.Read(original, saved.Layout, true), saved.Graces);
        var entry = File.ReadAllBytes(Destination).AsSpan(Entry(10), CharacterSize);
        int fog = MapReveal.Menu(saved.Layout) + 0x7F0;
        Assert.False(entry.Slice(fog, 0x1A0).ContainsAnyExcept((byte)255));
        Assert.True(entry.Slice(fog + 0x1A0, 8).SequenceEqual(original.AsSpan(fog + 0x1A0, 8)));
    }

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
