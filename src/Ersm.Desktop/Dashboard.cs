using System.IO;
using Ersm.Core;

namespace Ersm.Desktop;

public sealed record Dashboard(IReadOnlyList<SaveView> Sources, string? DiscoveryError)
{
    public SaveView[] MigrationChoices(SaveView selected) => Sources
        .Where(s => selected.CanMigrateFrom && s.CanCopy || selected.CanCopy && s.CanMigrateFrom)
        .DistinctBy(s => s.Path, StringComparer.OrdinalIgnoreCase).ToArray();

    public static Dashboard Load(string? localFile)
    {
        var sources = new List<SaveView>();
        string? error = null;
        try
        {
            foreach (var profile in SteamProfile.Discover())
                sources.Add(SaveView.Load(profile.FilePath, profile.SteamId));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = "Cannot scan the Elden Ring folder. Check access or open a save manually.";
        }

        if (localFile != null)
            sources.Add(SaveView.Load(localFile));
        return new Dashboard(sources, error);
    }
}

public sealed record SaveView(string Path, ulong? FolderId, DateTime Modified, SaveRoster? Roster, string? Error,
    string? Sha256 = null)
{
    public bool IsLocal => FolderId == null;
    private bool IsSave => Sha256 != null
        && System.IO.Path.GetExtension(Path).ToLowerInvariant() is ".sl2" or ".bak";
    public bool CanCopy => Roster?.Version == 260 && IsSave;
    public bool CanMigrateFrom => Roster?.Version == 251 && IsSave && Used > 0;
    public string SourceLabel => Roster == null ? "Unavailable"
        : $"{(IsLocal ? "Local" : "Steam")}   ·   v{Roster.Version}   ·   {Used}/10 slots";
    public string EditHint => (CanCopy && Used == 10 ? "All slots are full. Creation needs an empty slot. " : "") + EditMode;
    private string EditMode => Roster == null ? "Open a Windows Steam save to edit its characters."
        : CanMigrateFrom ? "Migrate to a v260 save. This older save stays unchanged."
        : CanCopy && !IsLocal ? "Steam edits save immediately. Keep your own backup."
        : CanCopy ? "Local file. Export edits to a new save."
        : "View only. Editing requires a version 260 .sl2 or .bak file.";
    public SaveEditor Editor => FolderId is ulong id
        ? SaveEditor.ForSteamProfile(new SteamProfile(id, Path))
        : new SaveEditor(new SteamProfile(Roster!.SteamId, Path));
    public bool CanSwap => CanCopy && Used > 0;
    public string Title => FolderId?.ToString() ?? System.IO.Path.GetFileName(Path);
    public string Account => Roster == null ? "" : $"Steam ID   {Roster.SteamId}";
    public string Timestamp => $"Modified {Modified:g}";
    public string Format => $"SL2   /   v{Roster?.Version}";
    public int Used => Roster?.Slots.Count(slot => slot.Character != null) ?? 0;
    public string Preview
    {
        get
        {
            if (Roster == null) return "Unable to read save";
            if (Used == 0) return "No characters";
            var names = Roster.Slots.Where(s => s.Character != null).Select(s => s.Character!.Name);
            return string.Join(", ", names.Take(2)) + (Used > 2 ? $"  +{Used - 2}" : "");
        }
    }

    public IEnumerable<SlotView> Slots => Roster?.Slots.Select(s => new SlotView(s)) ?? [];

    public static SaveView Load(string path, ulong? folderId = null)
    {
        try
        {
            var modified = File.GetLastWriteTime(path);
            var roster = SaveReader.ReadWithHash(path, out string hash, folderId);
            if (File.GetLastWriteTime(path) != modified)
                return Failed("The save changed while loading. Refresh to read it again.");
            return new SaveView(path, folderId, modified, roster, null, hash);
        }
        catch (InvalidDataException ex) { return Failed(ex.Message); }
        catch (UnauthorizedAccessException) { return Failed("Access denied. Choose a readable copy of this save."); }
        catch (FileNotFoundException) { return Failed("This file is missing. Open another copy or refresh the list."); }
        catch (IOException) { return Failed("Cannot read this file. Close the game, wait for Steam to finish syncing and refresh."); }

        SaveView Failed(string message) => new(path, folderId, default, null, message);
    }
}

public sealed record SlotView(SaveSlot Slot, string? SourceIssue = null)
{
    public string Number => Slot.Number.ToString("D2");
    public bool Empty => Slot.Character == null;
    public bool CanCopyFrom => !Empty && SourceIssue == null;
    public string Name => Slot.Character?.Name ?? "Empty slot";
    public string Level => Slot.Character?.Level.ToString() ?? "—";
    public string ChoiceDetail => SourceIssue != null ? "Unavailable" : Empty ? "" : $"Lv. {Level} · {Playtime}";
    // Keep the level and full time together when a long name wraps in a narrow slot picker.
    public string Summary => ChoiceDetail.Length == 0 ? $"{Number} · {Name}"
        : $"{Number} · {Name} · {ChoiceDetail.Replace(' ', '\u00a0')}";
    public string Minutes => Slot.Character?.Playtime is TimeSpan time
        ? $"{(int)time.TotalHours}h {time.Minutes:D2}m" : "—";
    public string Seconds => Slot.Character?.Playtime is TimeSpan time ? $" {time.Seconds:D2}s" : "";
    public string Playtime => Minutes + Seconds;
}
