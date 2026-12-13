namespace Ersm.Core.Tests;

public sealed class CharacterLibraryTests : BackupFixture
{
    [Fact]
    public void DuplicateNamesHaveIndependentCheckpointsInOneSnapshotAfterRestart()
    {
        Save.SetCharacter(10, "Mira", 42, 3605);
        Save.Write(Profile.FilePath);
        var roster = SaveReader.ReadWithHash(Profile.FilePath, out string hash);
        Assert.Equal(BackupFiles.Hash(Profile.FilePath), hash);
        var first = Store.SaveCheckpoint(hash, roster.Slots[0], "  Boss  ", "夜の騎士");
        var second = Store.SaveCheckpoint(hash, roster.Slots[9], "Boss");
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(hash, BackupFiles.Hash(Profile.FilePath));
        File.Delete(Profile.FilePath);

        var reopened = Restart();
        var library = reopened.Library();
        Assert.Equal(0, library.Unavailable);
        Assert.Equal([second, first], library.Entries);
        Assert.Equal("Boss", first.Label);
        Assert.Equal("夜の騎士", first.Checkpoint!.Notes);
        Assert.Equal(new SaveSlot(10, new Character("Mira", 42, TimeSpan.FromSeconds(3605))), second.Checkpoint!.Slot);
        Assert.Equal(DateTimeKind.Utc, first.CapturedUtc.Kind);
        Assert.Equal(hash, second.Sha256);
        Assert.Equal(28_967_888, reopened.History().SnapshotBytes);
        Assert.Null(reopened.Latest());
        Assert.Empty(reopened.History().Entries);
    }

    [Fact]
    public void RejectsDeletedSlotsStaleSelectionsAndBlankLabelsBeforePublication()
    {
        Save.SetCharacter(2, "Rowan", 12, 100, active: false);
        Save.Write(Profile.FilePath);
        var roster = SaveReader.ReadWithHash(Profile.FilePath, out string hash);
        var mira = roster.Slots[0];
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(hash, roster.Slots[1], "Deleted"));
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(hash, mira with { Number = 2 }, "Stale"));
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(hash, mira, "  "));
        // A reused slot can have exactly the same load-screen summary.
        Save.Bytes[900]++;
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(hash, mira, "Old Mira"));
        Assert.Empty(Store.Library().Entries);
        Assert.Equal(0, Store.History().SnapshotBytes);
    }

    [Fact]
    public void ArchivedCharacterSurvivesAutomaticExpiryWithoutChangingSchedule()
    {
        var monitor = new BackupMonitor(Store);
        monitor.Configure(new(true, Keep: 1));
        var original = Store.Latest()!;
        Save.SetCharacter(1, "Luna", 90, 3200);
        Save.Write(Profile.FilePath);
        var checkpoint = Store.SaveCheckpoint(original, 1, "Before");
        monitor.Poll(GameState.Closed, retry: true);
        var current = Store.Latest()!;
        Assert.NotEqual(original.Sha256, current.Sha256);
        Assert.Single(Store.History().Entries);
        Assert.Equal(original.Sha256, checkpoint.Sha256);
        Assert.Equal("Mira", Assert.Single(Restart().Library().Entries).Checkpoint!.Slot.Character!.Name);
        Store.SaveCheckpoint(checkpoint, 1, "Another label");
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Equal(current, Store.Latest());
        Assert.Equal(2, Store.Library().Entries.Count);
        Assert.Equal(2 * original.Bytes, Store.History().SnapshotBytes);
    }

    [Fact]
    public void RejectsWrongAccountsChangedRecordsAndDamagedSnapshots()
    {
        var backup = Store.Capture();
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(backup with { SteamId = 42 }, 1, "Wrong"));
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(backup, 11, "Invalid"));
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(backup, 2, "Empty"));
        var checkpoint = Store.SaveCheckpoint(backup, 1, "Good");
        string path = Path.Combine(AccountFolder, "records", $"{checkpoint.Id:N}.json");
        BackupFiles.WriteJson(path, checkpoint with
        {
            Checkpoint = checkpoint.Checkpoint! with { Slot = new(1, new("Fake", 90, TimeSpan.Zero)) }
        }, overwrite: true);
        Assert.Empty(Store.Library().Entries);
        Assert.Equal(1, Store.Library().Unavailable);
        BackupFiles.WriteJson(path, checkpoint, overwrite: true);
        using (var output = File.OpenWrite(Path.Combine(AccountFolder, "snapshots", backup.Sha256 + ".sl2")))
            output.WriteByte(0);
        Assert.Throws<InvalidDataException>(() => Store.SaveCheckpoint(backup, 1, "Broken"));
        Assert.Empty(Restart().Library().Entries);
        Assert.Equal(1, Store.Library().Unavailable);
    }

    [Fact]
    public void SearchesAcrossAccountsAndMoreThanTenArchivedCharacters()
    {
        var crowded = new SampleSave();
        for (int slot = 1; slot <= 10; slot++)
            crowded.SetCharacter(slot, $"英雄{slot}", (uint)slot, 200);
        crowded.Write(Profile.FilePath);
        var full = Store.Capture();
        for (int slot = 1; slot <= 10; slot++)
            Store.SaveCheckpoint(full, slot, "Victory", slot == 3 ? "Castle" : null);
        Save.SetCharacter(10, "Rowan", 75, 500);
        Save.Write(Profile.FilePath);
        Store.SaveCheckpoint(Store.Capture(), 10, "Bridge");

        var other = new SampleSave(42);
        other.SetCharacter(1, "英雄1", 12, 480);
        other.Write(Destination);
        var local = new BackupStore(new(42, Destination), Storage);
        var roster = SaveReader.ReadWithHash(Destination, out string hash);
        local.SaveCheckpoint(hash, roster.Slots[0], "Victory");
        Assert.False(local.Settings().Enabled);
        var library = CharacterLibrary.Load([Restart(), local]);
        Assert.Equal(12, library.Entries.Count);
        Assert.Equal(11, library.Search("", Profile.SteamId).Count());
        Assert.Equal(10, library.Search(" VICTORY ", Profile.SteamId).Count());
        Assert.Equal(42UL, Assert.Single(library.Search("英雄", 42)).SteamId);
        Assert.Equal(3, Assert.Single(library.Search("castle")).Checkpoint!.Slot.Number);
        Assert.Equal("Bridge", Assert.Single(library.Search("rowan")).Label);
    }
}
