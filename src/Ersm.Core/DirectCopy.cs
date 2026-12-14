namespace Ersm.Core;

public sealed class CopyPreview
{
    public string Destination { get; }
    public SaveRoster Current { get; }
    public string Before { get; }
    public string SourcePath { get; }
    public DateTime SourceModified { get; }
    public SaveRoster Source { get; }
    public string SourceHash { get; }
    public bool SameSave => SourcePath.Equals(Destination, StringComparison.OrdinalIgnoreCase);
    public bool IsMigration => Source.Version == 251;
    public bool ChangesAccount => Source.SteamId != Current.SteamId;
    public int? SuggestedSlot => Current.Slots.FirstOrDefault(s => s.Character == null)?.Number;
    private readonly string?[]? _sourceIssues;

    public string? SourceIssue(int slot)
    {
        if (slot is < 1 or > SaveLayout.SlotCount)
            throw new ArgumentOutOfRangeException(nameof(slot));
        return _sourceIssues?[slot - 1];
    }

    internal CopyPreview(SteamProfile profile, string destinationHash, string? sourcePath)
    {
        Destination = Path.GetFullPath(profile.FilePath);
        SourcePath = sourcePath == null ? Destination : Path.GetFullPath(sourcePath);
        if (Path.GetExtension(SourcePath).ToLowerInvariant() is not (".sl2" or ".bak"))
            throw new InvalidDataException("Select a .sl2 save or a .bak file.");

        SourceModified = File.GetLastWriteTime(SourcePath);
        Current = SaveReader.ReadWithHash(Destination, out string before, profile.SteamId);
        if (before != destinationHash)
            throw new InvalidDataException("The selected Steam save changed. Refresh the dashboard and try again.");
        Before = before;
        string hash = before;
        using var input = SameSave ? null : File.OpenRead(SourcePath);
        Source = SameSave ? Current : SaveReader.ReadWithHash(SourcePath, out hash);
        SourceHash = hash;
        if (Current.Version != 260 || Source.Version is not (251 or 260))
            throw new InvalidDataException("Choose a v260 destination and a v260 or v251 source. Downgrades are unsupported.");
        if (IsMigration)
            _sourceIssues = V251Migration.Inspect(input!, Source, Current.SteamId);
        else if (ChangesAccount)
            throw new InvalidDataException("Copies between v260 saves require the same Steam account.");
        if (SourceModified != File.GetLastWriteTime(SourcePath))
            throw new InvalidDataException("The source changed while loading. Open it again.");
    }

    public CopySelection Select(int from, int to) => new(this, from, to);
}

public sealed class CopySelection
{
    public CopyPreview Preview { get; }
    public SaveSlot Incoming { get; }
    public SaveSlot Target { get; }
    public SaveRoster After { get; }
    public bool ReplacesCharacter => Target.Character != null;

    internal CopySelection(CopyPreview preview, int from, int to)
    {
        if (from is < 1 or > SaveLayout.SlotCount || to is < 1 or > SaveLayout.SlotCount)
            throw new InvalidDataException("Select a source and destination slot.");
        if (preview.SameSave && from == to)
            throw new InvalidDataException("Choose a different destination slot in this save.");
        Preview = preview;
        Incoming = preview.Source.Slots[from - 1];
        if (Incoming.Character == null)
            throw new InvalidDataException("Choose an occupied source slot.");
        if (preview.SourceIssue(from) is string issue)
            throw new InvalidDataException(issue);
        Target = preview.Current.Slots[to - 1];
        var slots = preview.Current.Slots.ToArray();
        slots[to - 1] = new(to, Incoming.Character);
        After = preview.Current with { Slots = Array.AsReadOnly(slots) };
    }
}

public sealed partial class SaveEditor
{
    public CopyPreview PreviewCopy(string destinationHash, string? sourcePath = null) =>
        new(_profile, destinationHash, sourcePath);

    public void ExportCopy(CopySelection selection, string output, bool confirmed, bool replace,
        bool confirmAccountChange = false) =>
        ExportCopy(selection, output, confirmed, replace, GameProcess.Check, confirmAccountChange: confirmAccountChange);

    public void ApplyCopy(CopySelection selection, bool confirmed, bool replace, bool confirmAccountChange = false) =>
        WriteCopy(selection, null, confirmed, replace, GameProcess.Check, confirmAccountChange: confirmAccountChange);

    internal void ExportCopy(CopySelection selection, string output, bool confirmed, bool replace,
        Func<GameState> game, Action? staged = null, bool confirmAccountChange = false) =>
        WriteCopy(selection, NewExportPath(output), confirmed, replace, game, staged, confirmAccountChange);

    internal void WriteCopy(CopySelection selection, string? output, bool confirmed, bool replace,
        Func<GameState> game, Action? staged = null, bool confirmAccountChange = false)
    {
        var preview = selection.Preview;
        if (!confirmed || (selection.ReplacesCharacter && !replace)
            || preview.Destination != Path.GetFullPath(_profile.FilePath) || preview.Current.SteamId != SteamId)
            throw new InvalidDataException("Confirm the copy and any replacement for this Steam save.");
        if (preview.ChangesAccount && !confirmAccountChange)
            throw new InvalidDataException("Confirm that you own both Steam accounts and want to change the character's Steam ID.");
        CharacterPayload payload;
        using (var input = File.OpenRead(preview.SourcePath))
        {
            RequireHash(preview.SourcePath, preview.SourceHash);
            payload = CharacterCopy.Extract(input, selection.Incoming, preview.Source.SteamId,
                migrateTo: preview.IsMigration ? SteamId : null);
        }
        WriteVerified(preview.Before, output, game, (_, temp) =>
            CharacterCopy.Stage(payload, SteamId, _profile.FilePath, selection.Target.Number, temp),
            () =>
            {
                staged?.Invoke();
                if (!preview.SameSave) RequireHash(preview.SourcePath, preview.SourceHash);
            });
    }
}
