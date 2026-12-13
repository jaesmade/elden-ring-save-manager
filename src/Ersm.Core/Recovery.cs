using static Ersm.Core.BackupFiles;

namespace Ersm.Core;

public sealed record RecoveryPreview(string Destination, BackupRecord Source, SaveRoster Incoming,
    SaveRoster? Current, string? Before, string? UnverifiedCopy);

public enum RecoveryState { None, Unapplied, Applied, Unexpected }

internal sealed record RecoveryOperation(Guid Id, string Destination, ulong SteamId, Guid Source,
    Guid Protection, string Before, string After, bool Undo);

internal enum RecoveryStep { Staged, Journaled, Replaced }

public sealed partial class BackupStore
{
    private string Journal => Path.Combine(_folder, "recovery.json");
    private string Displaced(Guid operation) => $"{_profile.FilePath}.{operation:N}.displaced";

    public RecoveryPreview PreviewRecovery(BackupRecord selected)
    {
        using var accountLock = Lock();
        var incoming = VerifySelection(selected);
        string path = _profile.FilePath;
        string hash;
        try { hash = Hash(path); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(path, selected, incoming, null, null, null);
        }

        SaveRoster roster;
        try { roster = SaveReader.Read(path, _profile.SteamId); }
        catch (InvalidDataException)
        {
            string folder = Directory.CreateDirectory(Path.Combine(_folder, "unverified")).FullName;
            string raw = Path.Combine(folder, hash + ".raw");
            if (!File.Exists(raw))
            {
                string temp = TemporaryPath(folder);
                try
                {
                    Copy(path, temp);
                    RequireHash(temp, hash);
                    File.Move(temp, raw);
                }
                finally { File.Delete(temp); }
            }
            RequireHash(raw, hash);
            RequireHash(path, hash);
            return new(path, selected, incoming, null, hash, raw);
        }
        RequireHash(path, hash);
        return new(path, selected, incoming, roster, hash, null);
    }

    private SaveRoster VerifySelection(BackupRecord selected)
    {
        RequireRecord(selected);
        return Verify(selected);
    }

    private void RequireRecord(BackupRecord selected)
    {
        if (ReadRecord(Metadata(selected.Id)) != selected)
            throw new InvalidDataException("Backup record changed. Refresh and select it again.");
    }

    private static void RequireHash(string path, string expected)
    {
        if (Hash(path) != expected)
            throw new InvalidDataException("File changed. Review the current save and backups before continuing.");
    }

    private RecoveryOperation? ReadOperation()
    {
        RecoveryOperation operation;
        try { operation = ReadJson<RecoveryOperation>(Journal); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        if (operation.Destination != _profile.FilePath || operation.SteamId != _profile.SteamId
            || operation.Id == Guid.Empty || operation.Source == Guid.Empty || operation.Protection == Guid.Empty
            || !IsHash(operation.Before) || !IsHash(operation.After) || operation.Before == operation.After)
            throw new InvalidDataException("Incompatible recovery journal. Inspect the retained files.");
        return operation;
    }

    public RecoveryState InspectRecovery()
    {
        var operation = ReadOperation();
        if (operation == null) return RecoveryState.None;
        try
        {
            string current = Hash(_profile.FilePath);
            if (current == operation.Before && !File.Exists(Displaced(operation.Id))) return RecoveryState.Unapplied;
            if (current == operation.After && Hash(Displaced(operation.Id)) == operation.Before)
                return RecoveryState.Applied;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
        return RecoveryState.Unexpected;
    }

    // Only the synthetic test assembly can exercise replacement. No live configuration
    // is approved, so the desktop receives preview, inspection and export only.
    internal RecoveryPreview PreviewUndo()
    {
        var operation = ReadOperation() ?? throw new InvalidDataException("No recovery to undo.");
        var state = InspectRecovery();
        Guid source = (operation.Undo, state) switch
        {
            (false, RecoveryState.Applied) => operation.Protection,
            (true, RecoveryState.Unapplied) => operation.Source,
            _ => throw new InvalidDataException("Direct undo unavailable. Review a separate full recovery.")
        };
        var preview = PreviewRecovery(ReadRecord(Metadata(source)));
        if (preview.Before != (operation.Undo ? operation.Before : operation.After)
            || preview.Source.Sha256 != (operation.Undo ? operation.After : operation.Before))
            throw new InvalidDataException("The current save no longer matches this undo.");
        return preview;
    }

    internal void ReplaceDisposable(RecoveryPreview preview, bool confirmed, Func<GameState> game,
        bool undo = false, Action<RecoveryStep>? checkpoint = null)
    {
        string path = _profile.FilePath;
        var source = preview.Source;
        if (!confirmed || preview.Destination != path || source.SteamId != _profile.SteamId
            || preview.Current == null || preview.Before == null || preview.Before == source.Sha256
            || preview.Current.Version != source.SaveVersion)
            throw new InvalidDataException("Require a confirmed, different, compatible whole-save preview.");
        if (undo && PreviewUndo().Source != source)
            throw new InvalidDataException("Undo preview changed.");
        WriteVerified(new WholeSave(source, undo), preview.Before, game, checkpoint);
    }

    private abstract record SaveChange(BackupRecord? Source, string Reason);
    private sealed record WholeSave(BackupRecord Record, bool Undo)
        : SaveChange(Record, Undo ? "Before undo" : "Before recovery");
    private abstract record SlotChange(BackupRecord? Record, int Slot)
        : SaveChange(Record, $"Before character copy to slot {Slot:D2}");
    private sealed record CharacterChange(BackupRecord Checkpoint, int Target) : SlotChange(Checkpoint, Target);
    private sealed record ImportChange(CharacterPayload Payload, int Target, CopyPreview? OtherSave = null)
        : SlotChange(null, Target);
    private sealed record SwapChange(SwapPreview Preview)
        : SaveChange(null, $"Before swapping slots {Preview.First.Number:D2} and {Preview.Second.Number:D2}");

    private void WriteVerified(SaveChange change, string before, Func<GameState> game,
        Action<RecoveryStep>? checkpoint = null, string? export = null)
    {
        string path = _profile.FilePath;
        string relative = Path.GetRelativePath(Path.GetTempPath(), path);
        var source = change.Source;
        if (source is { SaveVersion: not 260 } || (export == null &&
            (Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal))))
            throw new InvalidDataException("Replacement is restricted to disposable version 260 test files.");
        using var accountLock = Lock();
        RequireClosed(game);
        RequireHash(path, before);
        if (source != null) RequireRecord(source);
        using var sourceGuard = source == null ? null : File.OpenRead(Snapshot(source.Sha256));
        if (source != null) Verify(source);
        var protection = CaptureLocked(BackupTrigger.BeforeChange, change.Reason, expectedHash: before);
        using var guard = File.OpenRead(Snapshot(protection.Sha256));
        var current = VerifySelection(protection);
        if (protection.SaveVersion != 260)
            throw new InvalidDataException("Destination changed during protection.");

        string temp = TemporaryPath(Path.GetDirectoryName(export ?? path)!);
        try
        {
            string after;
            BackupRecord? archive = null;
            if (change is SwapChange swap)
            {
                after = CharacterCopy.StageSwap(guard.Name, current, swap.Preview, temp);
                if (before == after) throw new InvalidDataException("Swapping these slots makes no change.");
            }
            else if (change is SlotChange transfer)
            {
                int target = transfer.Slot;
                var payload = transfer is ImportChange import ? import.Payload : CharacterCopy.Extract(sourceGuard!, source!);
                after = CharacterCopy.Stage(payload, SteamId, guard.Name, target, temp);
                if (before == after)
                    throw new InvalidDataException("This slot already contains that character version. Select another slot.");
                if (current.Slots[target - 1].Character is { } outgoing)
                {
                    archive = ArchiveLocked(protection, current, target,
                        $"Before copy · {outgoing.Name} · Slot {target:D2}", null);
                }
            }
            else
            {
                Copy(sourceGuard!.Name, temp);
                SaveReader.Read(temp, SteamId);
                after = source!.Sha256;
                RequireHash(temp, after);
            }
            checkpoint?.Invoke(RecoveryStep.Staged);
            using var archiveGuard = archive == null ? null : File.OpenRead(Metadata(archive.Id));
            if (archive != null) VerifySelection(archive);
            RequireRecord(protection);
            if (export != null)
            {
                RequireHash(temp, after);
                RequireClosed(game);
                if (change is ImportChange { OtherSave: { } other })
                    RequireHash(other.SourcePath, other.SourceHash);
                RequireHash(path, before);
                File.Move(temp, export);
                RequireHash(export, after);
                return;
            }
            var operation = new RecoveryOperation(Guid.NewGuid(), path, SteamId, source?.Id ?? protection.Id,
                protection.Id, before, after, change is WholeSave { Undo: true });
            string displaced = Displaced(operation.Id);
            WriteJson(Journal, operation, overwrite: true);
            checkpoint?.Invoke(RecoveryStep.Journaled);
            RequireHash(temp, operation.After);
            RequireClosed(game);
            RequireHash(path, operation.Before);
            File.Replace(temp, path, displaced);
            checkpoint?.Invoke(RecoveryStep.Replaced);
            RequireHash(displaced, operation.Before);
            RequireHash(path, operation.After);
            SaveReader.Read(path, _profile.SteamId);
        }
        finally { File.Delete(temp); }
    }

    private static void RequireClosed(Func<GameState> game)
    {
        if (game() != GameState.Closed)
            throw new InvalidDataException("Confirm the game has closed and wait for Steam Cloud to finish.");
    }
}
