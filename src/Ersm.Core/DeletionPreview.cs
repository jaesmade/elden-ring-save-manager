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

public sealed partial class SaveEditor
{
    public DeletionPreview PreviewDeletion(string expectedHash, int slot) => new(_profile, expectedHash, slot);
}
