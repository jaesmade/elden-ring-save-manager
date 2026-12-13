using System.Globalization;
using System.Text.Json.Serialization;
using static Ersm.Core.BackupFiles;

namespace Ersm.Core;

public enum BackupTrigger { Manual, Baseline, Interval, GameExit, BeforeChange, Checkpoint }

public sealed record BackupRecord(int Schema, Guid Id, ulong SteamId, uint SaveVersion,
    DateTime CapturedUtc, DateTime SourceUtc, BackupTrigger Trigger, string Sha256, long Bytes,
    string? Label = null, bool Pinned = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CheckpointData? Checkpoint = null);

public sealed record BackupEntry(BackupRecord Record, SaveRoster? Roster, string? Error);
public sealed record BackupHistory(IReadOnlyList<BackupEntry> Entries, long SnapshotBytes, int InvalidRecords);

/// <summary>One account's immutable snapshots and separately published capture records.</summary>
public sealed partial class BackupStore
{
    private readonly SteamProfile _profile;
    public ulong SteamId => _profile.SteamId;
    public string SaveFileName => Path.GetFileName(_profile.FilePath);
    private readonly string _folder;
    private string Snapshots => Path.Combine(_folder, "snapshots");
    private string Records => Path.Combine(_folder, "records");
    private string Snapshot(string hash) => Path.Combine(Snapshots, hash + ".sl2");
    private string Metadata(Guid id) => Path.Combine(Records, $"{id:N}.json");

    public static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ERSM");

    public BackupStore(SteamProfile profile, string? root = null)
    {
        _profile = profile;
        _folder = Path.Combine(root ?? DefaultRoot, profile.SteamId.ToString(CultureInfo.InvariantCulture));
    }

    internal FileStream Lock()
    {
        Directory.CreateDirectory(_folder);
        return File.Open(Path.Combine(_folder, "account.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    public BackupRecord Capture(string? label = null)
    {
        using var accountLock = Lock();
        return CaptureLocked(BackupTrigger.Manual, label);
    }

    internal Action<string, string> CopySource { get; init; } = Copy;

    private BackupRecord CaptureLocked(BackupTrigger reason, string? label,
        CheckpointData? checkpoint = null, string? expectedHash = null)
    {
        Directory.CreateDirectory(Snapshots);
        for (int attempt = 0; ; attempt++)
        {
            string temp = TemporaryPath(Snapshots);
            try
            {
                BackupRecord record;
                try
                {
                    var before = SourceStamp();
                    CopySource(_profile.FilePath, temp);
                    var roster = SaveReader.ReadWithHash(temp, out string hash, SteamId);
                    if (Hash(_profile.FilePath) != hash || SourceStamp() != before)
                        throw new IOException("Save changed during backup. Wait for Steam to finish and retry.");

                    record = new(1, Guid.NewGuid(), roster.SteamId, roster.Version, DateTime.UtcNow,
                        before.Modified, reason, hash, before.Length, label, Checkpoint: checkpoint);
                    ValidateCheckpoint(record, roster);
                }
                catch (Exception ex) when (attempt < 2 && ex is IOException or InvalidDataException)
                {
                    Thread.Sleep(150 << attempt);
                    continue;
                }

                if (expectedHash != null && expectedHash != record.Sha256)
                    throw new InvalidDataException("Save changed since selection. Refresh and select the character again.");
                string snapshot = Snapshot(record.Sha256);
                if (File.Exists(snapshot))
                    Verify(record);
                else
                    File.Move(temp, snapshot);
                WriteJson(Metadata(record.Id), record);
                return record;
            }
            finally { File.Delete(temp); }
        }
    }

    private (long Length, DateTime Modified) SourceStamp()
    {
        var info = new FileInfo(_profile.FilePath);
        return (info.Length, info.LastWriteTimeUtc);
    }

    private BackupRecord ReadRecord(string path)
    {
        var record = ReadJson<BackupRecord>(path);
        if (record.Schema != 1 || record.Id == Guid.Empty || path != Metadata(record.Id)
            || record.SteamId != _profile.SteamId || record.SaveVersion == 0 || record.Bytes <= 0
            || record.CapturedUtc.Kind != DateTimeKind.Utc || record.SourceUtc.Kind != DateTimeKind.Utc
            || !Enum.IsDefined(record.Trigger) || !IsHash(record.Sha256)
            || (record.Trigger == BackupTrigger.Checkpoint) != (record.Checkpoint != null)
            || (record.Checkpoint != null && string.IsNullOrWhiteSpace(record.Label)))
            throw new InvalidDataException("Incomplete or incompatible backup record.");
        return record;
    }

    private SaveRoster Verify(BackupRecord record)
    {
        string path = Snapshot(record.Sha256);
        using var guard = File.OpenRead(path);
        var roster = SaveReader.ReadWithHash(path, out string hash, SteamId);
        if (guard.Length != record.Bytes || hash != record.Sha256)
            throw new InvalidDataException("Snapshot size or SHA-256 mismatch.");
        if (roster.Version != record.SaveVersion)
            throw new InvalidDataException("Snapshot version differs from its record.");
        ValidateCheckpoint(record, roster);
        return roster;
    }

    public BackupHistory History() => ReadHistory(checkpoints: false);

    private BackupHistory ReadHistory(bool checkpoints)
    {
        var entries = new List<BackupEntry>();
        var verified = new Dictionary<string, SaveRoster>();
        int invalid = 0;
        if (Directory.Exists(Records))
        {
            foreach (string path in Directory.EnumerateFiles(Records, "*.json"))
            {
                BackupRecord record;
                try { record = ReadRecord(path); }
                catch (Exception ex) when (IsFileError(ex)) { invalid++; continue; }
                if ((record.Checkpoint != null) != checkpoints) continue;

                try
                {
                    if (!verified.TryGetValue(record.Sha256, out var roster))
                        verified[record.Sha256] = roster = Verify(record);
                    if (record.SaveVersion != roster.Version || record.Bytes != new FileInfo(Snapshot(record.Sha256)).Length)
                        throw new InvalidDataException("Snapshot metadata mismatch.");
                    ValidateCheckpoint(record, roster);
                    entries.Add(new(record, roster, null));
                }
                catch (Exception ex) when (IsFileError(ex)) { entries.Add(new(record, null, ex.Message)); }
            }
        }
        long size = Directory.Exists(Snapshots)
            ? new DirectoryInfo(Snapshots).EnumerateFiles("*.sl2").Sum(f => f.Length) : 0;
        return new(entries.OrderByDescending(e => e.Record.CapturedUtc).ToList(), size, invalid);
    }

    private string NewExportPath(string destination)
    {
        string full = Path.GetFullPath(destination);
        if (File.Exists(full) || Directory.Exists(full))
            throw new IOException("Choose a new file. Existing files cannot be replaced.");
        string folder = Path.GetDirectoryName(full)!;
        string game = Directory.GetParent(Path.GetDirectoryName(Path.GetFullPath(_profile.FilePath))!)!.FullName;
        string storage = Directory.GetParent(Path.GetFullPath(_folder))!.FullName;
        for (var parent = new DirectoryInfo(folder); parent != null; parent = parent.Parent)
        {
            if (parent.FullName.Equals(game, StringComparison.OrdinalIgnoreCase)
                || parent.FullName.Equals(storage, StringComparison.OrdinalIgnoreCase)
                || parent.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Choose a regular folder outside EldenRing and the backup store.");
        }

        return full;
    }

    public void Export(BackupRecord selected, string destination)
    {
        string full = NewExportPath(destination);
        using var accountLock = Lock();
        VerifySelection(selected);
        string temp = TemporaryPath(Path.GetDirectoryName(full)!);
        try
        {
            Copy(Snapshot(selected.Sha256), temp);
            if (Hash(temp) != selected.Sha256)
                throw new InvalidDataException("Export verification failed.");
            File.Move(temp, full);
        }
        finally { File.Delete(temp); }
    }
}
