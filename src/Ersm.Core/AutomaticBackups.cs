using static Ersm.Core.BackupFiles;

namespace Ersm.Core;

public sealed record BackupSettings(bool Enabled = false, int Minutes = 5, int Keep = 30)
{
    internal BackupSettings Validate() => Minutes is >= 1 and <= 1440 && Keep is >= 1 and <= 10000
        ? this : throw new InvalidDataException("Enter 1–1440 minutes and 1–10000 automatic versions.");
}

public sealed partial class BackupStore
{
    private string SettingsPath => Path.Combine(_folder, "schedule.json");

    public BackupSettings Settings()
    {
        try { return ReadJson<BackupSettings>(SettingsPath).Validate(); }
        catch (FileNotFoundException) { return new(); }
        catch (DirectoryNotFoundException) { return new(); }
    }

    internal void Configure(BackupSettings settings)
    {
        using var accountLock = Lock();
        WriteJson(SettingsPath, settings.Validate(), overwrite: true);
    }

    private List<BackupRecord> Index(out bool incomplete)
    {
        incomplete = false;
        var records = new List<BackupRecord>();
        if (Directory.Exists(Records))
        {
            foreach (string path in Directory.EnumerateFiles(Records, "*.json"))
            {
                try { records.Add(ReadRecord(path)); }
                catch (Exception ex) when (IsFileError(ex)) { incomplete = true; }
            }
        }
        return records.OrderByDescending(r => r.CapturedUtc).ToList();
    }

    internal BackupRecord? Latest() => Index(out _).FirstOrDefault(r => r.Checkpoint == null);

    internal (BackupRecord? Latest, string? Warning) Automatic(BackupTrigger reason)
    {
        using var accountLock = Lock();
        var settings = Settings();
        if (!settings.Enabled) return (null, null);

        var index = Index(out bool incomplete);
        string? warning = incomplete ? "Cleanup suspended. Check unreadable backup records." : null;
        var latest = index.FirstOrDefault(r => r.Checkpoint == null);
        if (latest != null && Hash(_profile.FilePath) == latest.Sha256)
        {
            Verify(latest);
            return (latest, warning);
        }

        var saved = CaptureLocked(reason, null);
        if (incomplete) return (saved, warning);
        index.Insert(0, saved);
        try { Prune(index, settings.Keep); }
        catch (Exception ex) when (IsFileError(ex)) { return (saved, $"Cleanup suspended. {ex.Message}"); }
        return (saved, null);
    }

    private void Prune(List<BackupRecord> newestFirst, int keep)
    {
        // Only these short-lived records can expire. Recovery operations, manual captures
        // and character checkpoints keep their own durable references.
        var operation = ReadOperation();
        var expired = newestFirst.Where(r => r.Id != operation?.Source && !r.Pinned && r.Label == null &&
            r.Trigger is BackupTrigger.Baseline or BackupTrigger.Interval or BackupTrigger.GameExit)
            .Skip(keep).ToHashSet();
        var retained = newestFirst.Except(expired).Select(r => r.Sha256).ToHashSet();
        foreach (var record in expired)
            File.Delete(Metadata(record.Id));
        foreach (string hash in expired.Select(r => r.Sha256).Distinct().Except(retained))
            File.Delete(Snapshot(hash));
    }
}
