using Ersm.Core;

namespace Ersm.Core.Tests;

public abstract class BackupFixture : IDisposable
{
    protected readonly DirectoryInfo Root = Directory.CreateTempSubdirectory("ersm-backup-");
    protected readonly SteamProfile Profile;
    protected readonly SampleSave Save = new();
    protected readonly string Storage;
    protected readonly BackupStore Store;
    protected string Destination => Path.Combine(Root.FullName, "export.sl2");
    protected string AccountFolder => Path.Combine(Storage, Profile.SteamId.ToString());

    protected BackupFixture()
    {
        var folder = Root.CreateSubdirectory("game/76561198000000001");
        Save.SetCharacter(1, "Mira", 128, 120);
        Save.Write(Path.Combine(folder.FullName, "ER0000.sl2"));
        Profile = SteamProfile.Discover(folder.Parent!.FullName).Single();
        Storage = Root.CreateSubdirectory("store").FullName;
        Store = Restart();
    }

    protected BackupStore Restart() => new(Profile, Storage);
    public void Dispose() => Root.Delete(recursive: true);
}

public sealed class BackupStoreTests : BackupFixture
{
    [Fact]
    public void ExportNameUsesOnlyTheSelectedSaveFileName()
    {
        Assert.Equal("ER0000.sl2", Store.SaveFileName);
        var profile = Profile with { FilePath = Path.Combine(Root.FullName, "Mira 01.SL2") };
        Assert.Equal("Mira 01.SL2", new BackupStore(profile, Storage).SaveFileName);
    }

    [Fact]
    public void ReusesContentAcrossRestartAndExportsWithoutTouchingGameFiles()
    {
        File.WriteAllText(Profile.FilePath + ".bak", "untouched");
        string original = BackupFiles.Hash(Profile.FilePath);
        var first = Store.Capture("Before the boss");
        var second = Store.Capture();
        Assert.NotEqual(first.Id, second.Id);
        var reopened = Restart();
        var history = reopened.History();
        Assert.Equal(2, history.Entries.Count);
        Assert.Equal(first.Bytes, history.SnapshotBytes);
        Assert.Equal(first, history.Entries.Last().Record);
        Assert.All(history.Entries, entry => Assert.Equal("Mira", entry.Roster!.Slots[0].Character!.Name));

        reopened.Export(first, Destination);
        Assert.Throws<IOException>(() => reopened.Export(second, Destination));
        Assert.Throws<IOException>(() => reopened.Export(first, Profile.FilePath + ".copy"));
        Assert.Equal(original, BackupFiles.Hash(Destination));
        Assert.Equal(original, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal("untouched", File.ReadAllText(Profile.FilePath + ".bak"));
    }

    [Fact]
    public void DetectsTamperingAtExportAndRefusesToReuseCorruptData()
    {
        var record = Store.Capture();
        var file = Directory.GetFiles(AccountFolder, "*.sl2", SearchOption.AllDirectories).Single();
        using (var output = File.OpenWrite(file)) output.WriteByte(0);
        Assert.Throws<InvalidDataException>(() => Store.Export(record, Destination));
        Assert.Throws<InvalidDataException>(() => Store.Capture());
        Assert.False(File.Exists(Destination));
        Assert.NotNull(Assert.Single(Store.History().Entries).Error);
    }

    [Fact]
    public void IgnoresInterruptedCopiesAndReportsIncompleteRecords()
    {
        Store.Capture();
        File.WriteAllText(Path.Combine(AccountFolder, "records", "partial.json"), "{}");
        File.WriteAllText(Path.Combine(AccountFolder, "snapshots", "partial.tmp"), "partial");
        var history = Restart().History();
        Assert.Equal(1, history.InvalidRecords);
        Assert.Single(history.Entries);
    }

    [Fact]
    public void LockedOrWrongAccountSaveCannotBeCaptured()
    {
        using (File.Open(Profile.FilePath, FileMode.Open, FileAccess.Write, FileShare.None))
            Assert.ThrowsAny<IOException>(() => Store.Capture());
        new SampleSave(Profile.SteamId + 1).Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.Capture());
        Assert.Empty(Store.History().Entries);
    }

    [Fact]
    public void FailedCopiesAreBoundedAndKeepLastGoodBackup()
    {
        var original = Store.Capture();
        int attempts = 0;
        var full = new BackupStore(Profile, Storage)
        {
            CopySource = (_, temp) =>
            {
                attempts++;
                File.WriteAllText(temp, "partial");
                throw new IOException("Disk full", unchecked((int)0x80070070));
            }
        };
        Assert.Throws<IOException>(() => full.Capture());
        Assert.Equal(3, attempts);
        Assert.Empty(Directory.GetFiles(AccountFolder, "*.tmp", SearchOption.AllDirectories));
        Assert.Equal(original, Assert.Single(Store.History().Entries).Record);
    }

    [Fact]
    public void RetriesChangedSourceEvenWhenSizeAndTimestampAreIdentical()
    {
        int attempts = 0;
        var racing = new BackupStore(Profile, Storage)
        {
            CopySource = (source, temp) =>
            {
                BackupFiles.Copy(source, temp);
                if (++attempts != 1) return;
                var modified = File.GetLastWriteTimeUtc(source);
                Save.SetCharacter(2, "Rowan", 50, 6000);
                Save.Write(source);
                File.SetLastWriteTimeUtc(source, modified);
            }
        };
        var result = racing.Capture();
        Assert.Equal(2, attempts);
        Assert.Equal(BackupFiles.Hash(Profile.FilePath), result.Sha256);
        Assert.Single(Store.History().Entries);
    }
}
