using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

public sealed class KeepsakeComparisonTests : EditorFixture
{
    private int AddStart(int slot, string name, byte id, byte? gift = null)
    {
        var option = V260CreationOption.All.First(t => t.ClassId == id && (gift == null || t.Gift == gift));
        var payload = V260NativeStart.Build(option, slot, name, Profile.SteamId, new byte[16]);
        Save.Bytes[Flag(slot)] = 1;
        payload.Entry.CopyTo(Save.Bytes, Entry(slot));
        payload.Profile.CopyTo(Save.Bytes, SaveLayout.Profile(slot));
        return Entry(slot) + 16 + CreationComparison.PlayerOffset(payload.Entry.AsSpan(16));
    }

    [Fact]
    public void ClassSpellsAreNotKeepsakeCandidates()
    {
        foreach (byte id in new byte[] { 4, 5, 6, 8 }) AddStart(id, "Spell", id);
        Save.Write(Profile.FilePath);
        var rows = KeepsakeComparison.Read(Profile.FilePath);
        Assert.Equal(4, rows.Count);
        Assert.All(rows, row => Assert.Empty(row.Items));
    }

    [Fact]
    public void IdentifiesAllTenChoicesInOneSaveIncludingKeyItems()
    {
        for (byte code = 0; code <= 9; code++) AddStart(code + 1, $"K{code}", 0, code);
        Save.Write(Profile.FilePath);
        var rows = KeepsakeComparison.Read(Profile.FilePath);
        Assert.Equal(10, rows.Count);
        Assert.Empty(rows[0].Items);
        uint[] quantities = [0, 1, 1, 1, 1, 3, 2, 5, 5, 1];
        for (byte code = 1; code <= 9; code++)
        {
            Assert.Equal(code, rows[code].Code);
            var item = Assert.Single(rows[code].Items);
            Assert.True(item.InHistory);
            Assert.Equal(quantities[code], item.Quantity);
        }
        Assert.Equal(0xB000251Cu, rows[5].Items[0].Handle);
        Assert.Equal(0xB0001F40u, rows[6].Items[0].Handle);
        Assert.Equal(10, CreationTemplate.Discover(Path.GetDirectoryName(Profile.FilePath)!, Profile.SteamId).Count);
    }

    [Fact]
    public void ReportsFreshSlotsAndIgnoresProgressedCharactersWithoutWriting()
    {
        AddStart(2, "KSeed", 1);
        AddStart(9, "KNone", 0);
        Save.Write(Profile.FilePath);
        string before = CurrentHash;
        var rows = KeepsakeComparison.Read(Profile.FilePath);
        Assert.Equal(2, rows.Count);
        Assert.Equal("KSeed", rows[0].Name);
        Assert.Equal(3, rows[0].Code);
        Assert.Equal(new KeepsakeItem(0xB000271A, 1, 457, true), Assert.Single(rows[0].Items));
        Assert.Equal(9, rows[1].Slot);
        Assert.Equal(0, rows[1].Code);
        Assert.Empty(rows[1].Items);
        Assert.Equal(before, CurrentHash);
    }

    [Fact]
    public void UnknownCodeCanBeInspectedButDoesNotAuthorizeCreation()
    {
        int player = AddStart(7, "New", 1);
        Save.Bytes[player + 0xBB] = Save.Bytes[SaveLayout.Profile(7) + 0x244] = 99;
        int item = player + 0x3A8 + 12 * 12;
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(item), 0xA000000C);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(item + 4), 3);
        Save.Write(Profile.FilePath);
        var row = Assert.Single(KeepsakeComparison.Read(Profile.FilePath));
        Assert.Equal(99, row.Code);
        Assert.Equal(new KeepsakeItem(0xA000000C, 3, 457, false), Assert.Single(row.Items));
        Assert.Throws<InvalidDataException>(() => CreationComparison.VerifyStart(Profile.FilePath, 7));
        Assert.Empty(CreationTemplate.Discover(Path.GetDirectoryName(Profile.FilePath)!, Profile.SteamId));
    }

    [Fact]
    public void RejectsConflictingProfileAndImpossibleEntryCount()
    {
        int player = AddStart(3, "KNone", 0);
        int gift = SaveLayout.Profile(3) + 0x244;
        Save.Bytes[gift] = 3;
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => KeepsakeComparison.Read(Profile.FilePath));
        Save.Bytes[gift] = 0;
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(player + 0x3A4), uint.MaxValue);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => KeepsakeComparison.Read(Profile.FilePath));
    }
}
