using System.Security.Cryptography;
using System.Text;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// Native options require no file. A capture-backed option stays bound to
// the verified source, its content hash and the same Steam account.
public sealed class CreationTemplate
{
    internal const int MaxSampleSeconds = 38;
    private readonly V260CreationOption? _native;
    public bool IsNative => _native != null;
    public string? FilePath { get; }
    public int SourceSlot { get; }
    public TimeSpan Playtime { get; }
    internal string? Hash { get; }
    internal ulong Owner { get; }
    public CharacterDraft Options { get; }
    public IReadOnlyList<AppearanceSlider> Sliders { get; } = [];

    private CreationTemplate(ulong owner, V260CreationOption option)
    {
        _native = option;
        Owner = owner;
        Options = option.Draft;
        Sliders = AppearanceSlider.Catalogue.Where(s => s.Option == option).ToArray();
    }

    public static IReadOnlyList<CreationTemplate> NativeStarts(ulong owner) =>
        V260CreationOption.All.Select(option => new CreationTemplate(owner, option)).ToArray();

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
                    if (slot.Character == null || slot.Character.Playtime.TotalSeconds > MaxSampleSeconds) continue;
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
        foreach (var choice in V260CreationOption.All)
        {
            if ((id, body, option, keepsake) != (choice.ClassId, choice.Body, choice.Voice, choice.Gift)) continue;
            var draft = choice.Draft;
            var appearance = V260Appearance.FromDraft(draft);
            if (appearance == null || !appearance.ProfileFace.SequenceEqual(payload.Profile.AsSpan(0x3A, 288)))
                continue;
            CreationComparison.CheckBlocks(data, payload.Profile, StartCheck.World,
                age: draft.Age, preset: draft.Appearance, creationOwner: owner);
            return draft;
        }
        return null;
    }

    internal CharacterPayload Create(int slotNumber, string name, ulong owner, ReadOnlySpan<byte> header,
        AppearanceEdits? looks = null)
    {
        if (CharacterDraft.NameError(name) is string error) throw new InvalidDataException(error);
        if (owner != Owner) throw new InvalidDataException("The selected Steam account changed.");
        if (_native != null) return V260NativeStart.Build(_native, slotNumber, name, owner, header, looks);
        if (looks is { IsEmpty: false }) throw new InvalidDataException("Sample starts keep their original appearance.");
        using var file = File.OpenRead(FilePath!);
        var roster = SaveReader.ReadWithHash(file.Name, out string hash, owner);
        var slot = roster.Slots[SourceSlot - 1];
        if (hash != Hash || roster.Version != 260 || slot.Character == null)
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
    private readonly byte[] _header;
    public string Destination { get; }
    public SaveRoster Current { get; }
    public SaveRoster Proposed { get; }
    public CharacterDraft Draft { get; }
    public CreationTemplate Template { get; }
    public bool RevealMap { get; }
    public bool ExportOnly => RevealMap || !Draft.Looks.IsEmpty;
    internal string Before { get; }

    internal CreationPreview(string path, string hash, SaveRoster current, CreationTemplate template, int slot, string name,
        AppearanceEdits looks, bool revealMap = false)
    {
        RevealMap = revealMap;
        Destination = path;
        Before = hash;
        Current = current;
        Template = template;
        _header = template.IsNative ? RandomNumberGenerator.GetBytes(16) : [];
        Draft = template.Options with { Name = name, Slot = slot, Looks = looks };
        var slots = current.Slots.ToArray();
        slots[slot - 1] = new(slot, CreatePayload().Slot.Character);
        Proposed = current with { Slots = Array.AsReadOnly(slots) };
    }

    internal CharacterPayload CreatePayload()
    {
        var payload = Template.Create(Draft.Slot, Draft.Name, Current.SteamId, _header, Draft.Looks);
        if (RevealMap)
        {
            // Validate the pristine world before intentionally changing its map state.
            CreationComparison.CheckBlocks(payload.Entry.AsSpan(16), payload.Profile, StartCheck.World,
                preset: Draft.Appearance, creationOwner: Current.SteamId, reviewed: Draft);
            MapReveal.RevealAll(payload, Current.SteamId);
        }
        return payload;
    }
}

public sealed partial class SaveEditor
{
    public CreationPreview PreviewCreation(string expectedHash, int slot, CreationTemplate template, string name,
        AppearanceEdits? looks = null, bool revealMap = false)
    {
        if (slot is < 1 or > SlotCount || template.Owner != SteamId)
            throw new InvalidDataException("Choose a valid slot and a starting save from this Steam account.");
        using var file = File.OpenRead(_profile.FilePath);
        var current = ReadCurrent(expectedHash);
        var target = current.Slots[slot - 1];
        if (target.Character != null) throw new InvalidDataException("Creation requires an empty slot.");
        CharacterCopy.ValidateRosterSlot(CharacterCopy.ReadEntry(file, target), SteamId, false);
        return new(_profile.FilePath, expectedHash, current, template, slot, name, looks ?? AppearanceEdits.Empty, revealMap);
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
        if (output == null && preview.ExportOnly)
            throw new InvalidDataException("Map reveals and custom looks are available for export only.");
        WriteVerified(preview.Before, output, game, (current, temp) =>
        {
            if (current.Slots[draft.Slot - 1].Character != null)
                throw new InvalidDataException("Creation requires an empty slot.");
            var payload = preview.CreatePayload();
            if (preview.Proposed.Slots[draft.Slot - 1].Character != payload.Slot.Character)
                throw new InvalidDataException("The proposed character changed.");
            string hash = CharacterCopy.Stage(payload, SteamId, _profile.FilePath, draft.Slot, temp, creating: true);
            if (CreationComparison.VerifyRoster(_profile.FilePath, temp, draft.Slot) != 0)
                throw new InvalidDataException("Unexpected global changes after the profile table.");
            if (preview.RevealMap)
            {
                using var stagedFile = File.OpenRead(temp);
                var entry = CharacterCopy.ReadEntry(stagedFile, preview.Proposed.Slots[draft.Slot - 1]);
                if (!entry.AsSpan().SequenceEqual(payload.Entry))
                    throw new InvalidDataException("The exported character differs from the revealed map preview.");
            }
            else CreationComparison.VerifyDraft(temp, draft);
            return hash;
        }, staged);
    }
}
