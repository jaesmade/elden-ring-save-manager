using System.Text;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// The supported combinations are the intersection of tested starts and
// verified, same-account captures. Never mix fields from different starts.
public sealed class CreationTemplate
{
    public string FilePath { get; }
    public int SourceSlot { get; }
    public TimeSpan Playtime { get; }
    internal string Hash { get; }
    internal ulong Owner { get; }
    public CharacterDraft Options { get; }

    private CreationTemplate(string path, string hash, ulong owner, SaveSlot source, CharacterDraft options)
    {
        FilePath = path;
        Hash = hash;
        Owner = owner;
        SourceSlot = source.Number;
        Playtime = source.Character!.Playtime;
        Options = options;
    }

    public static IReadOnlyList<CreationTemplate> Discover(string folder, ulong owner)
    {
        var found = new Dictionary<CharacterDraft, CreationTemplate>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.sl2").Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var file = File.OpenRead(path);
                var roster = SaveReader.ReadWithHash(path, out string hash, owner);
                if (roster.Version != 260) continue;
                foreach (var slot in roster.Slots)
                {
                    if (slot.Character == null || slot.Character.Playtime.TotalSeconds > 38) continue;
                    try
                    {
                        var payload = CharacterCopy.Extract(file, slot, owner);
                        var options = Identify(payload, owner);
                        if (options != null)
                            found.TryAdd(options, new(file.Name, hash, owner, slot, options));
                    }
                    catch (InvalidDataException) { /* Other slots can still be valid fresh starts. */ }
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // Ignore incomplete, incompatible or unreadable files in a mixed sample folder.
            }
        }
        return found.Values.ToArray();
    }

    private static CharacterDraft? Identify(CharacterPayload payload, ulong owner)
    {
        var data = payload.Entry.AsSpan(16);
        var player = data[CreationComparison.PlayerOffset(data)..];
        byte body = player[0xB6], id = player[0xB7], option = player[0xBA], keepsake = player[0xBB];
        if (body > 1) return null;
        foreach (var preset in new[] { "Warrior", "Truth-Seeker", "Aristocrat" })
        foreach (var age in new[] { "Young", "Mature", "Aged" })
        {
            string? origin = (id, body, preset, age, option, keepsake) switch
            {
                (0, 1, "Aristocrat", _, 2, 0) => "Vagabond",
                (0, 0, "Aristocrat", _, 0, 0) => "Vagabond",
                (0, _, "Warrior" or "Truth-Seeker", _, 0, 0) => "Vagabond",
                (1, 1, "Warrior", "Young", 0, 3) => "Warrior",
                (3, 1, "Warrior", "Aged", 0, 0) => "Bandit",
                (7, 1, "Warrior", "Young", 0, 0) => "Samurai",
                (9, 1, "Warrior", "Young", 0, 0) => "Wretch",
                _ => null
            };
            if (origin == null) continue;
            var draft = new CharacterDraft(0, "", StartingClass.BaseClasses.Single(c => c.Name == origin),
                body == 1 ? "Type A" : "Type B", preset, keepsake == 0 ? "None" : "Recorded keepsake (code 3)")
                { Age = age };
            var appearance = V260Appearance.FromDraft(draft);
            if (appearance == null || !appearance.ProfileFace.SequenceEqual(payload.Profile.AsSpan(0x3A, 288)))
                continue;
            CreationComparison.CheckBlocks(data, payload.Profile, StartCheck.World,
                age: age, preset: preset, creationOwner: owner);
            return draft;
        }
        return null;
    }

    internal CharacterPayload Create(string name, ulong owner)
    {
        if (CharacterDraft.NameError(name) is string error) throw new InvalidDataException(error);
        using var file = File.OpenRead(FilePath);
        var roster = SaveReader.ReadWithHash(FilePath, out string hash, owner);
        var slot = roster.Slots[SourceSlot - 1];
        if (owner != Owner || hash != Hash || roster.Version != 260 || slot.Character == null)
            throw new InvalidDataException("The starting save changed. Reopen Create and choose a verified start.");
        var payload = CharacterCopy.Extract(file, slot, owner);
        if (Identify(payload, owner) != Options) throw new InvalidDataException("The starting options changed.");

        // Preserve the complete captured entry, including unknown fields. Only
        // update the two verified UTF-16 name fields. Stage refreshes checksums.
        var data = payload.Entry.AsSpan(16);
        var field = data.Slice(CreationComparison.PlayerOffset(data) + 0x94, 32);
        field.Clear();
        Encoding.Unicode.GetBytes(name, field);
        field.CopyTo(payload.Profile);
        CreationComparison.CheckBlocks(data, payload.Profile, StartCheck.World,
            age: Options.Age, preset: Options.Appearance, creationOwner: owner);
        return payload with { Slot = new(SourceSlot, slot.Character with { Name = name }) };
    }
}

public sealed class CreationPreview
{
    public string Destination { get; }
    public SaveRoster Current { get; }
    public SaveRoster Proposed { get; }
    public CharacterDraft Draft { get; }
    public CreationTemplate Template { get; }
    internal string Before { get; }

    internal CreationPreview(string path, string hash, SaveRoster current, CreationTemplate template, int slot, string name)
    {
        Destination = path;
        Before = hash;
        Current = current;
        Template = template;
        Draft = template.Options with { Name = name, Slot = slot };
        var slots = current.Slots.ToArray();
        slots[slot - 1] = new(slot, template.Create(name, current.SteamId).Slot.Character);
        Proposed = current with { Slots = Array.AsReadOnly(slots) };
    }
}

public sealed partial class SaveEditor
{
    public CreationPreview PreviewCreation(string expectedHash, int slot, CreationTemplate template, string name)
    {
        if (slot is < 1 or > SlotCount || template.Owner != SteamId)
            throw new InvalidDataException("Choose a valid slot and a starting save from this Steam account.");
        using var file = File.OpenRead(_profile.FilePath);
        var current = ReadCurrent(expectedHash);
        var target = current.Slots[slot - 1];
        if (target.Character != null) throw new InvalidDataException("Creation requires an empty slot.");
        CharacterCopy.ValidateRosterSlot(CharacterCopy.ReadEntry(file, target), SteamId, false);
        return new(_profile.FilePath, expectedHash, current, template, slot, name);
    }

    public void ExportCreation(CreationPreview preview, string output, bool confirmed) =>
        WriteCreation(preview, NewExportPath(output), confirmed, GameProcess.Check);

    public void ApplyCreation(CreationPreview preview, bool confirmed) =>
        WriteCreation(preview, null, confirmed, GameProcess.Check);

    internal void WriteCreation(CreationPreview preview, string? output, bool confirmed, Func<GameState> game,
        Action? staged = null)
    {
        if (!confirmed || preview.Destination != _profile.FilePath || preview.Current.SteamId != SteamId)
            throw new InvalidDataException("Confirm creation in the selected save.");
        var draft = preview.Draft;
        WriteVerified(preview.Before, output, game, (current, temp) =>
        {
            if (current.Slots[draft.Slot - 1].Character != null)
                throw new InvalidDataException("Creation requires an empty slot.");
            var payload = preview.Template.Create(draft.Name, SteamId);
            if (preview.Proposed.Slots[draft.Slot - 1].Character != payload.Slot.Character)
                throw new InvalidDataException("The proposed character changed.");
            string hash = CharacterCopy.Stage(payload, SteamId, _profile.FilePath, draft.Slot, temp, creating: true);
            if (CreationComparison.VerifyRoster(_profile.FilePath, temp, draft.Slot) != 0)
                throw new InvalidDataException("Unexpected global changes after the profile table.");
            CreationComparison.VerifyPreset(temp, draft.Slot, StartCheck.World, draft.Appearance, draft.Age);
            return hash;
        }, staged);
    }
}
