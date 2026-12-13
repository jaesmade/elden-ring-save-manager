using static Ersm.Core.BackupFiles;

namespace Ersm.Core;

public sealed record CheckpointData(SaveSlot Slot, string? Notes);

public sealed record CharacterLibrary(IReadOnlyList<BackupRecord> Entries, int Unavailable)
{
    public static CharacterLibrary Load(IEnumerable<BackupStore> stores)
    {
        var libraries = stores.Select(store => store.Library()).ToList();
        return new(libraries.SelectMany(l => l.Entries).OrderByDescending(r => r.CapturedUtc).ToList(),
            libraries.Sum(l => l.Unavailable));
    }

    public IEnumerable<BackupRecord> Search(string query, ulong? steamId = null)
    {
        string term = query.Trim();
        bool Matches(string? value) => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
        return Entries.Where(r => (steamId == null || r.SteamId == steamId)
            && (Matches(r.Label) || Matches(r.Checkpoint!.Notes) || Matches(r.Checkpoint.Slot.Character!.Name)));
    }
}

public sealed partial class BackupStore
{
    public CharacterLibrary Library()
    {
        var history = ReadHistory(checkpoints: true);
        var valid = history.Entries.Where(e => e.Roster != null).Select(e => e.Record).ToList();
        return new(valid, history.InvalidRecords + history.Entries.Count - valid.Count);
    }

    public BackupRecord SaveCheckpoint(string hash, SaveSlot slot, string label, string? notes = null)
    {
        if (!IsHash(hash) || slot.Character == null || string.IsNullOrWhiteSpace(label))
            throw new InvalidDataException("Select an occupied slot and enter a checkpoint label.");
        using var accountLock = Lock();
        return CaptureLocked(BackupTrigger.Checkpoint, label.Trim(), new(slot, notes?.Trim()), hash);
    }

    public BackupRecord SaveCheckpoint(BackupRecord source, int slot, string label, string? notes = null)
    {
        using var accountLock = Lock();
        return ArchiveLocked(source, VerifySelection(source), slot, label, notes);
    }

    private BackupRecord ArchiveLocked(BackupRecord source, SaveRoster roster, int slot, string label, string? notes)
    {
        var selected = roster.Slots.SingleOrDefault(s => s.Number == slot);
        if (selected?.Character == null || string.IsNullOrWhiteSpace(label))
            throw new InvalidDataException("Select an occupied slot and enter a checkpoint label.");

        // Publish an independent reference before releasing the lock. The original
        // automatic record can now expire without losing the underlying snapshot.
        var record = source with
        {
            Id = Guid.NewGuid(), CapturedUtc = DateTime.UtcNow, Trigger = BackupTrigger.Checkpoint,
            Label = label.Trim(), Pinned = false, Checkpoint = new(selected, notes?.Trim())
        };
        WriteJson(Metadata(record.Id), record);
        return record;
    }

    private static void ValidateCheckpoint(BackupRecord record, SaveRoster roster)
    {
        if (record.Checkpoint is { } data &&
            (data.Slot?.Character == null || !roster.Slots.Contains(data.Slot)))
            throw new InvalidDataException("The selected character does not match the verified slot.");
    }
}
