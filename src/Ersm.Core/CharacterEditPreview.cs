using System.Text;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// Keep the selected slot and source hash fixed while the draft changes.
public sealed class CharacterEditPreview
{
    public string Destination { get; }
    public SaveSlot Original { get; }
    public SaveSlot Proposed { get; }
    public bool HasChanges => Original != Proposed;
    internal string Before { get; }
    internal ulong Owner { get; }
    internal int NameOffset { get; }
    internal const int NameSize = 32;

    internal CharacterEditPreview(SteamProfile profile, string hash, SaveSlot slot, FileStream input)
    {
        if (slot.Character is not { } character)
            throw new InvalidDataException("Choose an occupied slot to edit.");
        Destination = profile.FilePath;
        Owner = profile.SteamId;
        Before = hash;
        Original = Proposed = slot;
        var entry = CharacterCopy.ReadEntry(input, slot);
        var layout = CharacterLayout.Read(entry, Owner, character, 260);
        NameOffset = layout.PlayerOffset + 0x94;
        var name = entry.AsSpan(NameOffset, NameSize);
        Span<byte> summary = stackalloc byte[NameSize];
        input.Position = Profile(slot.Number);
        input.ReadExactly(summary);
        if (!name.SequenceEqual(summary) || !name.StartsWith(Encoding.Unicode.GetBytes(character.Name)))
            throw new InvalidDataException("The saved character names disagree or contain invalid UTF-16.");
    }

    private CharacterEditPreview(CharacterEditPreview source, string name)
    {
        Destination = source.Destination;
        Owner = source.Owner;
        Before = source.Before;
        NameOffset = source.NameOffset;
        Original = source.Original;
        Proposed = Original with { Character = Original.Character! with { Name = name } };
    }

    public CharacterEditPreview WithName(string name)
    {
        if (CharacterDraft.NameError(name) is string error) throw new InvalidDataException(error);
        return new(this, name);
    }

    internal void UpdateName(Span<byte> entry, Span<byte> profile)
    {
        if (!HasChanges) return;
        var field = entry.Slice(NameOffset, NameSize);
        field.Clear();
        Encoding.Unicode.GetBytes(Proposed.Character!.Name, field);
        field.CopyTo(profile);
    }
}

public sealed partial class SaveEditor
{
    public CharacterEditPreview PreviewCharacterEdit(string expectedHash, int slot)
    {
        if (slot is < 1 or > SlotCount) throw new InvalidDataException("Choose a slot from 01 to 10.");
        using var input = File.OpenRead(_profile.FilePath);
        var current = ReadCurrent(expectedHash);
        return new(_profile, expectedHash, current.Slots[slot - 1], input);
    }

    public void ExportCharacterEdit(CharacterEditPreview preview, string output, bool confirmed) =>
        WriteCharacterEdit(preview, NewExportPath(output), confirmed, GameProcess.Check);

    public void ApplyCharacterEdit(CharacterEditPreview preview, bool confirmed) =>
        WriteCharacterEdit(preview, null, confirmed, GameProcess.Check);

    internal void WriteCharacterEdit(CharacterEditPreview preview, string? output, bool confirmed,
        Func<GameState> game, Action? staged = null)
    {
        if (!confirmed || preview.Destination != _profile.FilePath || preview.Owner != SteamId)
            throw new InvalidDataException("Confirm the character edit for the selected save and slot.");
        WriteVerified(preview.Before, output, game, (current, temp) =>
            CharacterCopy.StageCharacterEdit(_profile.FilePath, current, preview, temp), staged);
    }
}
