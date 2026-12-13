namespace Ersm.Core.Tests;

public sealed class BackupMonitorTests : BackupFixture
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new();

    private void AdvanceSave(uint level)
    {
        Save.SetCharacter(1, "Mira", level, 900);
        Save.Write(Profile.FilePath);
    }

    [Fact]
    public async Task OptInSkipsUnchangedVersionsAndCoalescesOverlappingIntervals()
    {
        var monitor = new BackupMonitor(Store, _clock);
        monitor.Poll(GameState.Running);
        Assert.Empty(Store.History().Entries);
        monitor.Configure(new(true));
        _clock.Now = _clock.Now.AddMinutes(5);
        monitor.Poll(GameState.Running);
        Assert.Single(Store.History().Entries);
        AdvanceSave(150);
        _clock.Now = _clock.Now.AddMinutes(4);
        monitor.Poll(GameState.Running);
        Assert.Single(Store.History().Entries);
        _clock.Now = _clock.Now.AddMinutes(1);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => monitor.Poll(GameState.Running))));
        Assert.Equal([BackupTrigger.Interval, BackupTrigger.Baseline],
            Store.History().Entries.Select(e => e.Record.Trigger));
        Assert.Null(monitor.Status.Error);
    }

    [Fact]
    public void WaitsForConfirmedExitAndRechecksAfterSync()
    {
        var monitor = new BackupMonitor(Store, _clock);
        monitor.Configure(new(true));
        monitor.Poll(GameState.Running);
        AdvanceSave(140);
        monitor.Poll(GameState.Unknown);
        _clock.Now = _clock.Now.AddMinutes(10);
        monitor.Poll(GameState.Unknown);
        monitor.Poll(GameState.Closed);
        Assert.Single(Store.History().Entries);
        _clock.Now = _clock.Now.AddSeconds(5);
        monitor.Poll(GameState.Closed);
        Assert.Equal(BackupTrigger.GameExit, Store.Latest()!.Trigger);
        AdvanceSave(141);
        _clock.Now = _clock.Now.AddSeconds(20);
        monitor.Poll(GameState.Closed);
        Assert.Equal(BackupFiles.Hash(Profile.FilePath), Store.Latest()!.Sha256);
        Assert.Equal(3, Store.History().Entries.Count);
    }

    [Fact]
    public void RestartCatchesMissedChangesAndSettingsAreIsolated()
    {
        new BackupMonitor(Store, _clock).Configure(new(true, 2, 4));
        AdvanceSave(155);
        var other = new BackupStore(new SteamProfile(Profile.SteamId + 1, Profile.FilePath), Storage);
        Assert.False(other.Settings().Enabled);
        var monitor = new BackupMonitor(Restart(), _clock);
        monitor.Poll(GameState.Closed);
        Assert.Equal(new BackupSettings(true, 2, 4), monitor.Status.Settings);
        Assert.Equal(2, Store.History().Entries.Count);
        Assert.Empty(other.History().Entries);
        monitor.Configure(new(false));
        AdvanceSave(160);
        new BackupMonitor(Restart(), _clock).Poll(GameState.Running);
        Assert.Equal(2, Store.History().Entries.Count);
    }

    [Fact]
    public void PrunesOnlyUnreferencedAutomaticDataAndSuspendsOnUnreadableIndex()
    {
        var monitor = new BackupMonitor(Store, _clock);
        monitor.Configure(new(true, 1, 1));
        var manual = monitor.Manual();
        AdvanceSave(131);
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Equal(2, Store.History().Entries.Count);
        Store.Export(manual, Destination);
        AdvanceSave(132);
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Equal(2 * manual.Bytes, Store.History().SnapshotBytes);
        File.WriteAllText(Path.Combine(AccountFolder, "records", "broken.json"), "{");
        AdvanceSave(133);
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Contains("suspended", monitor.Status.Error);
        Assert.Equal(3, Store.History().Entries.Count);
    }

    [Fact]
    public void ProtectedAutomaticRecordsSurviveRetention()
    {
        var monitor = new BackupMonitor(Store, _clock);
        monitor.Configure(new(true, 1, 1));
        var first = Store.Latest()!;
        BackupFiles.WriteJson(Path.Combine(AccountFolder, "records", $"{first.Id:N}.json"),
            first with { Pinned = true }, overwrite: true);
        AdvanceSave(131);
        monitor.Poll(GameState.Closed, retry: true);
        var second = Store.Latest()!;
        BackupFiles.WriteJson(Path.Combine(AccountFolder, "records", $"{second.Id:N}.json"),
            second with { Label = "Checkpoint" }, overwrite: true);
        AdvanceSave(132);
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Equal(3, Store.History().Entries.Count);
    }

    [Fact]
    public void FailedBaselineCanBeRetried()
    {
        var monitor = new BackupMonitor(Store, _clock);
        using (File.Open(Profile.FilePath, FileMode.Open, FileAccess.Write, FileShare.None))
            monitor.Configure(new(true));
        Assert.NotNull(monitor.Status.Error);
        Assert.Null(monitor.Status.LastBackupUtc);
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Null(monitor.Status.Error);
        Assert.Equal(Store.Latest()!.CapturedUtc, monitor.Status.LastBackupUtc);
    }
}
