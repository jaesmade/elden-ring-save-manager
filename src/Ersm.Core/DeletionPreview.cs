namespace Ersm.Core;

/// <summary>A proposed roster only. No empty character entry is generated.</summary>
public sealed class DeletionPreview
{
    public string Destination { get; }
    public string Before { get; }
    public SaveRoster Current { get; }
    public SaveSlot Selected { get; }
    public SaveRoster Proposed { get; }
    public bool LastCharacter => Proposed.Slots.All(s => s.Character == null);

    internal DeletionPreview(SteamProfile profile, string expectedHash, int slot)
    {
        if (slot is < 1 or > SaveLayout.SlotCount)
            throw new InvalidDataException("Select a slot from 01 to 10.");
        Destination = profile.FilePath;
        using var input = File.OpenRead(Destination);
        Current = SaveReader.ReadWithHash(Destination, out string hash, profile.SteamId);
        if (hash != expectedHash)
            throw new InvalidDataException("The save changed. Refresh and select the character again.");
        Before = hash;
        Selected = Current.Slots[slot - 1];
        if (Current.Version != 260 || Selected.Character == null)
            throw new InvalidDataException("Select an occupied slot in a version 260 Steam save.");
        CharacterCopy.Extract(input, Selected, profile.SteamId);
        var slots = Current.Slots.ToArray();
        slots[slot - 1] = new(slot, null);
        Proposed = Current with { Slots = Array.AsReadOnly(slots) };
    }
}

public sealed partial class BackupStore
{
    public DeletionPreview PreviewDeletion(string expectedHash, int slot) => new(_profile, expectedHash, slot);

    public BackupRecord ProtectBeforeDeletion(DeletionPreview preview, bool confirmed) =>
        ProtectBeforeDeletion(preview, confirmed, GameProcess.Check);

    internal BackupRecord ProtectBeforeDeletion(DeletionPreview preview, bool confirmed, Func<GameState> game)
    {
        if (!confirmed || preview.Destination != _profile.FilePath || preview.Current.SteamId != SteamId)
            throw new InvalidDataException("Confirm recovery protection for the selected Steam save.");
        using var accountLock = Lock();
        RequireClosed(game);
        RequireHash(_profile.FilePath, preview.Before);
        int slot = preview.Selected.Number;
        string label = $"Before deletion · {preview.Selected.Character!.Name} · Slot {slot:D2}";
        var full = CaptureLocked(BackupTrigger.BeforeChange, label, expectedHash: preview.Before);
        using var guard = File.OpenRead(Snapshot(full.Sha256));
        var current = VerifySelection(full);
        if (current.Slots[slot - 1] != preview.Selected)
            throw new InvalidDataException("The selected character changed during backup.");
        var checkpoint = ArchiveLocked(full, current, slot, label, null);
        VerifySelection(checkpoint);
        CharacterCopy.Extract(guard, checkpoint);
        RequireRecord(full);
        RequireClosed(game);
        RequireHash(_profile.FilePath, preview.Before);
        return checkpoint;
    }
}
