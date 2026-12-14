using System.IO;
using Ersm.Core;

namespace Ersm.Desktop;

public sealed record Dashboard(IReadOnlyList<SaveView> Sources, string? DiscoveryError)
{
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
    public bool CanCopy => Roster?.Version == 260 && Sha256 != null
        && System.IO.Path.GetExtension(Path).ToLowerInvariant() is ".sl2" or ".bak";
    public string EditHint => Roster == null ? "Open a Windows Steam save to edit its characters."
        : Roster.Version == 251 ? "To migrate a character, select a v260 save and choose Copy here in an empty slot."
        : CanCopy && !IsLocal ? "Apply edits to this Steam save or export a copy. Keep your own backup."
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
    public string Summary => SourceIssue != null ? $"{Number}   ·   {Name}   ·   Unavailable"
        : Empty ? $"{Number}   ·   {Name}" : $"{Number}   ·   {Name}   ·   Lv. {Level}   ·   {Playtime}";
    public string Playtime => Slot.Character?.Playtime is TimeSpan time
        ? $"{(int)time.TotalHours}h {time.Minutes:D2}m" : "—";
}
