using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class MigrationTests : EditorFixture
{
    private string Other => Path.Combine(Root.FullName, "older.sl2.bak");

    [Fact]
    public void MigratesEligibleSlotFromMixedSaveWithoutRewritingVersionOrHistory()
    {
        var source = new SampleSave();
        source.SetCharacter(1, "Mira", 12, 33);
        WriteUInt32LittleEndian(source.Bytes.AsSpan(784), 210);
        source.SetV251Character(2, olderHistory: true);
        source.Write(Other);

        var preview = Editor.PreviewCopy(CurrentHash, Other);
        Assert.True(preview.IsMigration);
        Assert.False(preview.ChangesAccount);
        Assert.Contains("v210", preview.SourceIssue(1));
        Assert.Throws<InvalidDataException>(() => preview.Select(1, 2));
        Assert.Null(preview.SourceIssue(2));
        var copy = preview.Select(2, 2);
        Editor.ExportCopy(copy, Destination, true, false, Closed);
        DirectCopyTests.AssertTransfer(Save.Bytes, source.Bytes, 2, 2, Destination);
        var result = SaveReader.Read(Destination, Profile.SteamId);
        Assert.Equal(260u, result.Version);
        Assert.Equal(copy.After.Slots, result.Slots);
        Assert.Equal(preview.Before, CurrentHash);
        Assert.Equal(preview.SourceHash, Hash(Other));
    }

    [Fact]
    public void RequiresSeparateOwnerAndReplacementConsentAndChangesOnlyTheStructuralOwner()
    {
        var source = new SampleSave(Profile.SteamId + 1);
        int owner = source.SetV251Character(4);
        source.Write(Other);
        var steam = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        var copy = steam.PreviewCopy(CurrentHash, Other).Select(4, 1);
        Assert.True(copy.Preview.ChangesAccount);
        Assert.True(copy.ReplacesCharacter);
        Assert.Throws<InvalidDataException>(() => steam.ExportCopy(copy, Destination, true, true));
        Assert.Throws<InvalidDataException>(() => steam.ApplyCopy(copy, true, true));
        Assert.Throws<InvalidDataException>(() => steam.WriteCopy(copy, null, true, false, Closed, confirmAccountChange: true));
        Assert.Throws<InvalidDataException>(() => steam.WriteCopy(copy, null, false, true, Closed, confirmAccountChange: true));
        Assert.False(File.Exists(Destination));
        Assert.Equal(copy.Preview.Before, CurrentHash);

        steam.ExportCopy(copy, Destination, true, true, Closed, confirmAccountChange: true);
        Assert.Equal(copy.Preview.Before, CurrentHash);
        steam.WriteCopy(copy, null, true, true, Closed, confirmAccountChange: true);
        Assert.Equal(Hash(Destination), CurrentHash);
        Assert.Equal(copy.Preview.SourceHash, Hash(Other));
        WriteUInt64LittleEndian(source.Bytes.AsSpan(owner), Profile.SteamId);
        int entry = 768 + 3 * 2621456;
        MD5.HashData(source.Bytes.AsSpan(entry + 16, 2621440), source.Bytes.AsSpan(entry, 16));
        DirectCopyTests.AssertTransfer(Save.Bytes, source.Bytes, 4, 1, Profile.FilePath);

        // An unconverted slot can be removed and reused, but cannot masquerade as a v260 package.
        Assert.Throws<InvalidDataException>(() => steam.ExportPackage(CurrentHash, 1, Other + ".ersmchar"));
        var deletion = steam.PreviewDeletion(CurrentHash, 1);
        steam.WriteDeletion(deletion, null, true, Closed);
        var restore = steam.PreviewCopy(CurrentHash, Other).Select(4, 1);
        steam.WriteCopy(restore, null, true, false, Closed, confirmAccountChange: true);
        Assert.Equal(Hash(Destination), CurrentHash);
    }

    [Fact]
    public void RejectsBadLengthsHistoryProfileAndOwnerEvenWhenAnOwnerPatternMatches()
    {
        var source = new SampleSave();
        int owner = source.SetV251Character(1);
        source.SetV251Character(2);
        int Slot(int number) => 784 + (number - 1) * 2621456;
        WriteUInt64LittleEndian(source.Bytes.AsSpan(owner), Profile.SteamId + 1);
        source.SetV251Character(3);
        WriteUInt32LittleEndian(source.Bytes.AsSpan(Slot(3) + 0x13501), uint.MaxValue);
        source.SetV251Character(4);
        WriteUInt32LittleEndian(source.Bytes.AsSpan(Slot(4) + 0x1F5C02), uint.MaxValue);
        int wrongBase = source.SetV251Character(5);
        source.Bytes[wrongBase - 12]++;
        source.SetV251Character(6);
        source.Bytes[Slot(6) + 0xA035 + 0x94]++;
        source.Write(Other);

        var preview = Editor.PreviewCopy(CurrentHash, Other);
        Assert.Contains("Steam ID", preview.SourceIssue(1));
        Assert.Null(preview.SourceIssue(2));
        foreach (int n in new[] { 1, 3, 4, 5, 6 })
            Assert.Throws<InvalidDataException>(() => preview.Select(n, 2));
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void RejectsDowngradesAndStaleMigrationSources()
    {
        var source = new SampleSave(Profile.SteamId + 1);
        source.SetV251Character(2);
        source.Write(Other);
        var copy = Editor.PreviewCopy(CurrentHash, Other).Select(2, 2);
        var older = new SaveEditor(new SteamProfile(Profile.SteamId + 1, Other));
        Assert.Throws<InvalidDataException>(() => older.PreviewCopy(copy.Preview.SourceHash, Profile.FilePath));
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, false, Closed,
            () => Save.Write(Other), confirmAccountChange: true));
        Assert.Throws<InvalidDataException>(() => Editor.ExportCopy(copy, Destination, true, false, Closed,
            confirmAccountChange: true));
        Assert.False(File.Exists(Destination));
        Assert.Equal(copy.Preview.Before, CurrentHash);
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }
}
