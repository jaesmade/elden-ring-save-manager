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
        CharacterCopy.ValidateRosterSlot(CharacterCopy.ReadEntry(input, Selected), profile.SteamId, true);
        var slots = Current.Slots.ToArray();
        slots[slot - 1] = new(slot, null);
        Proposed = Current with { Slots = Array.AsReadOnly(slots) };
    }
}

public sealed partial class SaveEditor
{
    public DeletionPreview PreviewDeletion(string expectedHash, int slot) => new(_profile, expectedHash, slot);

    public void ExportDeletion(DeletionPreview preview, string output, bool confirmed) =>
        WriteDeletion(preview, NewExportPath(output), confirmed, GameProcess.Check);

    public void ApplyDeletion(DeletionPreview preview, bool confirmed) =>
        WriteDeletion(preview, null, confirmed, GameProcess.Check);

    internal void WriteDeletion(DeletionPreview preview, string? output, bool confirmed,
        Func<GameState> game, Action? staged = null)
    {
        if (!confirmed || preview.Destination != _profile.FilePath || preview.Current.SteamId != SteamId)
            throw new InvalidDataException("Confirm deletion for the selected save and slot.");
        WriteVerified(preview.Before, output, game, (current, temp) =>
            CharacterCopy.StageDeletion(_profile.FilePath, current, preview, temp), staged);
    }
}
