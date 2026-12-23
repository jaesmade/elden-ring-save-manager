using System.Text;

namespace Ersm.Core;

// Display data only. Neither list order nor display names represent save IDs.
public sealed record StartingClass(string Name, int Level, int Vigor, int Mind, int Endurance,
    int Strength, int Dexterity, int Intelligence, int Faith, int Arcane, string Gear)
{
    public static IReadOnlyList<StartingClass> BaseClasses { get; } = Array.AsReadOnly<StartingClass>([
        new("Vagabond", 9, 15, 10, 11, 14, 13, 9, 9, 7, "Longsword, Halberd, Heater Shield"),
        new("Warrior", 8, 11, 12, 11, 10, 16, 10, 8, 9, "Two Scimitars, Riveted Wooden Shield"),
        new("Hero", 7, 14, 9, 12, 16, 9, 7, 8, 11, "Battle Axe, Large Leather Shield"),
        new("Bandit", 5, 10, 11, 10, 9, 13, 9, 8, 14, "Great Knife, Shortbow, Buckler"),
        new("Astrologer", 6, 9, 15, 9, 8, 12, 16, 7, 9, "Astrologer's Staff, Short Sword, Scripture Wooden Shield"),
        new("Prophet", 7, 10, 14, 8, 11, 10, 7, 16, 10, "Short Spear, Finger Seal, Rickety Shield"),
        new("Samurai", 9, 12, 11, 13, 12, 15, 9, 8, 8, "Uchigatana, Longbow, Red Thorn Roundshield"),
        new("Prisoner", 9, 11, 12, 11, 11, 14, 14, 6, 9, "Estoc, Glintstone Staff, Rift Shield"),
        new("Confessor", 10, 10, 13, 10, 12, 12, 9, 14, 9, "Broadsword, Finger Seal, Blue Crest Heater Shield"),
        new("Wretch", 1, 10, 10, 10, 10, 10, 10, 10, 10, "Club")
    ]);
}

public sealed record CharacterDraft(int Slot, string Name, StartingClass Origin,
    string Body, string Appearance, string Keepsake)
{
    public string Age { get; init; } = "Young";

    public static string? NameError(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Enter a character name.";
        if (name.Length > 16) return "The name exceeds the 16 UTF-16 unit profile limit.";
        for (int i = 0; i < name.Length;)
        {
            if (!Rune.TryGetRuneAt(name, i, out var rune) || Rune.IsControl(rune))
                return "Remove control characters or incomplete Unicode characters.";
            i += rune.Utf16SequenceLength;
        }
        return null;
    }

    public string Summary => $"""
        Slot {Slot:D2} · {Name} · {Origin.Name} · Level {Origin.Level}
        {Body} · {Appearance} · {Age} · Keepsake: {Keepsake}
        Vigor {Origin.Vigor} · Mind {Origin.Mind} · Endurance {Origin.Endurance}
        Strength {Origin.Strength} · Dexterity {Origin.Dexterity} · Intelligence {Origin.Intelligence}
        Faith {Origin.Faith} · Arcane {Origin.Arcane}
        Starting gear: {Origin.Gear}
        """;
}
