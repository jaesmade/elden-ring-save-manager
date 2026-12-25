#:property PublishAot=false
#:project ../src/Ersm.Core/Ersm.Core.csproj

using Ersm.Core;

// Each pair supplies a capture and its independently observed HUD balance.
if (args.Length is not (5 or 7) || !int.TryParse(args[0], out int slot) || slot is < 1 or > 10)
{
    Console.Error.WriteLine("Usage: CompareRunes <slot> <before.sl2> <held> <gain.sl2> <held> [<spend.sl2> <held>]");
    return 1;
}

try
{
    ulong? owner = null;
    CharacterEditPreview? previous = null;
    for (int index = 1; index < args.Length; index += 2)
    {
        string path = Path.GetFullPath(args[index]);
        var roster = SaveReader.ReadWithHash(path, out string hash, owner);
        owner = roster.SteamId;
        var editor = new SaveEditor(new SteamProfile(roster.SteamId, path));
        var current = editor.PreviewCharacterEdit(hash, slot);
        var character = current.Original.Character!;
        if (current.OriginalRunes is not { } runes)
            throw new InvalidDataException($"Cannot verify the rune fields in {Path.GetFileName(path)}.");
        Console.WriteLine($"{Path.GetFileName(path)} · slot {slot:D2} · held {runes.Held} · lifetime {runes.Lifetime}");
        if (!uint.TryParse(args[index + 1], out uint expected) || expected != runes.Held)
            throw new InvalidDataException("The observed held amount differs from the save.");
        if (previous != null)
        {
            var prior = previous.Original.Character!;
            if (prior.Name != character.Name || prior.Level != character.Level || character.Playtime < prior.Playtime)
                throw new InvalidDataException("Use the same character and level in chronological order.");
            var balance = previous.OriginalRunes!.Value;
            if (index == 3 ? runes.Held <= balance.Held : runes.Held >= balance.Held)
                throw new InvalidDataException("Expected a gain followed by an optional purchase.");
            if (previous.WithHeldRunes(expected).ProposedRunes != runes)
                throw new InvalidDataException("Lifetime earnings differ from the predicted change.");
        }
        previous = current;
    }
    Console.WriteLine("Held balances, lifetime totals, profile copies and rune checksums match.");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
