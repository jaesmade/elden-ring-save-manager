using System.Text;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// Keep the selected slot and source hash fixed while the draft changes.
public sealed class CharacterEditPreview
{
    public string Destination { get; }
    public SaveSlot Original { get; }
    public SaveSlot Proposed { get; }
    public RuneBalance? OriginalRunes { get; }
    public RuneBalance? ProposedRunes { get; }
    public bool NameChanged => Original != Proposed;
    public bool RunesChanged => OriginalRunes != ProposedRunes;
    public bool HasChanges => NameChanged || RunesChanged;
    internal string Before { get; }
    internal ulong Owner { get; }
    internal CharacterLayout Layout { get; }
    internal int NameOffset => Layout.PlayerOffset + 0x94;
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
        Layout = CharacterLayout.Read(entry, Owner, character, 260);
        var name = entry.AsSpan(NameOffset, NameSize);
        Span<byte> summary = stackalloc byte[ProfileSize];
        input.Position = Profile(slot.Number);
        input.ReadExactly(summary);
        if (!name.SequenceEqual(summary[..NameSize]) || !name.StartsWith(Encoding.Unicode.GetBytes(character.Name)))
            throw new InvalidDataException("The saved character names disagree or contain invalid UTF-16.");
        OriginalRunes = ProposedRunes = V260Runes.Read(entry, summary, Layout);
    }

    private CharacterEditPreview(CharacterEditPreview source, SaveSlot proposed, RuneBalance? runes)
    {
        Destination = source.Destination;
        Owner = source.Owner;
        Before = source.Before;
        Layout = source.Layout;
        Original = source.Original;
        Proposed = proposed;
        OriginalRunes = source.OriginalRunes;
        ProposedRunes = runes;
    }

    public CharacterEditPreview WithName(string name)
    {
        if (CharacterDraft.NameError(name) is string error) throw new InvalidDataException(error);
        return new(this, Original with { Character = Original.Character! with { Name = name } }, ProposedRunes);
    }

    // Both modes describe the entire edit relative to the original save.
    public CharacterEditPreview WithHeldRunes(uint balance) => ChangeRunes(balance, add: false);
    public CharacterEditPreview WithAddedRunes(uint amount) => ChangeRunes(amount, add: true);

    private CharacterEditPreview ChangeRunes(uint value, bool add)
    {
        if (OriginalRunes is not { } saved)
            throw new InvalidDataException("Cannot verify this character's rune balance.");
        return new(this, Proposed, saved.Set(add ? (ulong)saved.Held + value : value));
    }

    internal void UpdateName(Span<byte> entry, Span<byte> profile)
    {
        if (!NameChanged) return;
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
