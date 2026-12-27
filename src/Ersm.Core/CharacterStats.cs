namespace Ersm.Core;

public sealed record CharacterAttributes(int Vigor, int Mind, int Endurance, int Strength,
    int Dexterity, int Intelligence, int Faith, int Arcane)
{
    public const int Maximum = 99;
    public const int MaximumLevel = 713;
    public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly<string>(
        [nameof(Vigor), nameof(Mind), nameof(Endurance), nameof(Strength),
         nameof(Dexterity), nameof(Intelligence), nameof(Faith), nameof(Arcane)]);

    public int Level => Vigor + Mind + Endurance + Strength + Dexterity + Intelligence + Faith + Arcane - 79;
    public int[] Values() => [Vigor, Mind, Endurance, Strength, Dexterity, Intelligence, Faith, Arcane];
    public static CharacterAttributes Minimums(StartingClass origin) => new(origin.Vigor, origin.Mind,
        origin.Endurance, origin.Strength, origin.Dexterity, origin.Intelligence, origin.Faith, origin.Arcane);

    public static CharacterAttributes FromValues(ReadOnlySpan<int> values)
    {
        if (values.Length != Names.Count) throw new InvalidDataException("Enter all eight attributes.");
        return new(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7]);
    }

    public string? Error(StartingClass origin)
    {
        int[] values = Values(), minimums = Minimums(origin).Values();
        for (int i = 0; i < values.Length; i++)
            if (values[i] < minimums[i] || values[i] > Maximum)
                return $"{Names[i]} must be between {minimums[i]} and {Maximum} for {origin.Name}.";
        return null;
    }

    // An optional shortcut. No separate level can be written without matching points.
    public CharacterAttributes SpreadToLevel(StartingClass origin, int target)
    {
        if (Error(origin) is string error) throw new InvalidDataException(error);
        if (target < origin.Level || target > MaximumLevel)
            throw new InvalidDataException($"Choose a level from {origin.Level} to {MaximumLevel}.");
        int[] values = Values(), minimums = Minimums(origin).Values();
        int remaining = target - Level;
        int step = Math.Sign(remaining);
        while (remaining != 0)
        {
            int before = remaining;
            for (int i = 0; i < values.Length && remaining != 0; i++)
            {
                int next = values[i] + step;
                if (next < minimums[i] || next > Maximum) continue;
                values[i] = next;
                remaining -= step;
            }
            if (before == remaining) throw new InvalidDataException("Cannot allocate the requested level.");
        }
        return FromValues(values);
    }
}

public readonly record struct Vital(int Current, int Maximum, int Base)
{
    internal bool Valid => Current >= 0 && Current <= Maximum && Maximum > 0 && Base > 0;

    internal Vital Adjust(string attribute, int previousBase, int newBase, bool crimsonAmber = false)
    {
        if (previousBase == newBase) return this;
        int percent = crimsonAmber ? 106 : 100;
        if (Base != previousBase || Maximum != previousBase * percent / 100)
            throw new InvalidDataException($"Remove effects that modify {attribute} or its bar, save in game and try again.");
        int max = newBase * percent / 100;
        // Keep a full bar full. Never refill a partially depleted bar.
        return new(Current == Maximum ? max : Math.Min(Current, max), max, newBase);
    }
}

public sealed record CharacterStats(StartingClass Origin, CharacterAttributes Attributes,
    Vital Hp, Vital Fp, Vital Stamina, bool CrimsonAmber)
{
    public int Level => Attributes.Level;

    internal CharacterStats Allocate(CharacterAttributes next)
    {
        if (next.Error(Origin) is string error) throw new InvalidDataException(error);
        return this with
        {
            Attributes = next,
            Hp = Hp.Adjust("Vigor", Health(Attributes.Vigor), Health(next.Vigor), CrimsonAmber),
            Fp = Fp.Adjust("Mind", Focus(Attributes.Mind), Focus(next.Mind)),
            Stamina = Stamina.Adjust("Endurance", Energy(Attributes.Endurance), Energy(next.Endurance))
        };
    }

    // Piecewise growth curves, rounded down only after interpolation.
    // https://coremined.com/eldenring/soft-caps/
    internal static int Health(int vigor) => vigor switch
    {
        <= 25 => (int)(300 + 500 * Math.Pow((vigor - 1) / 24d, 1.5)),
        <= 40 => (int)(800 + 650 * Math.Pow((vigor - 25) / 15d, 1.1)),
        <= 60 => (int)(1450 + 450 * (1 - Math.Pow((60 - vigor) / 20d, 1.2))),
        _ => (int)(1900 + 200 * (1 - Math.Pow((99 - vigor) / 39d, 1.2)))
    };

    internal static int Focus(int mind) => mind switch
    {
        <= 15 => 50 + 45 * (mind - 1) / 14,
        <= 35 => 95 + 105 * (mind - 15) / 20,
        <= 60 => (int)(200 + 150 * (1 - Math.Pow((60 - mind) / 25d, 1.2))),
        _ => 350 + 100 * (mind - 60) / 39
    };

    internal static int Energy(int endurance) => endurance switch
    {
        <= 15 => 80 + 25 * (endurance - 1) / 14,
        <= 30 => 105 + 25 * (endurance - 15) / 15,
        <= 50 => 130 + 25 * (endurance - 30) / 20,
        _ => 155 + 15 * (endurance - 50) / 49
    };

    internal uint LevelCost()
    {
        // Sum whole rune prices from the class start. The maximum is
        // 1,692,566,842 for a Wretch at 713.
        long total = 0;
        for (int level = Origin.Level; level < Level; level++)
        {
            long rate = 10 + 2 * Math.Max(0, level - 11);
            total += rate * (level + 81) * (level + 81) / 100 + 1;
        }
        return checked((uint)total);
    }
}
