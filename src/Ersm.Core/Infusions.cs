using System.Globalization;

namespace Ersm.Core;

public sealed record GearOption(uint Id, string Name, EquipmentKind Kind, int MaxUpgrade, string Content)
{
    public bool IsLegendary => EquipmentCatalog.LegendaryBit(Id) != 0;
}
public sealed record WeaponSkill(uint Id, string Name, string DefaultAffinity, IReadOnlyList<string> Affinities);

// Vanilla EquipParamWeapon and EquipParamGem compatibility fields only.
// https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data/items
// Infusions.txt omits base-game weapons with a fixed skill. Expansion rows
// marked "-" have a fixed skill and still require the expansion content flag.
internal static class Infusions
{
    private sealed record Weapon(string Type, string[] Affinities, bool Expansion);
    private sealed record Ash(uint Id, string Name, string Default, string[] Affinities, string[] Types, bool Expansion);

    private static readonly string[] AffinityNames = ["Standard", "Heavy", "Keen", "Quality", "Fire", "Flame Art",
        "Lightning", "Sacred", "Magic", "Cold", "Poison", "Blood", "Occult"];

    private static readonly Dictionary<uint, Weapon> Weapons = Rows("Infusions").ToDictionary(
        p => uint.Parse(p[0], CultureInfo.InvariantCulture), p => new Weapon(p[1], p[2].Split('|'), p[3] == "1"));
    private static readonly Ash[] Ashes = Rows("Ashes").Select(p => new Ash(uint.Parse(p[0], CultureInfo.InvariantCulture),
        p[1], p[2], p[3].Split('|'), p[4].Split('|'), p[5] == "1")).OrderBy(a => a.Name).ToArray();

    private static IEnumerable<string[]> Rows(string name)
    {
        using var stream = typeof(Infusions).Assembly.GetManifestResourceStream($"Ersm.Core.{name}.txt")!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line) yield return line.Split(';');
    }

    internal static string Affinity(uint weapon) => AffinityNames[weapon % 10000 / 100];
    internal static string Name(uint id) => id == 0 ? "Original skill" : Ashes.FirstOrDefault(a => a.Id == id)?.Name ?? $"Ash #{id}";

    internal static IReadOnlyList<WeaponSkill> Skills(uint weapon, bool expansion)
    {
        if (!Weapons.TryGetValue(weapon / 10000 * 10000, out var rule) || rule.Type == "-"
            || (rule.Expansion && !expansion)) return [];
        var skills = new List<WeaponSkill> { new(0, Name(0), "Standard", ["Standard"]) };
        foreach (var ash in Ashes)
        {
            if (ash.Expansion && !expansion || !ash.Types.Contains(rule.Type)) continue;
            var allowed = AffinityNames.Intersect(rule.Affinities).Intersect(ash.Affinities).ToArray();
            if (allowed.Length == 0) continue;
            string preferred = allowed.Contains(ash.Default) ? ash.Default : allowed[0];
            skills.Add(new(ash.Id, ash.Name, preferred, Array.AsReadOnly(allowed)));
        }
        return skills.AsReadOnly();
    }

    internal static uint Infuse(uint id, WeaponSkill skill, string affinity)
    {
        int code = Array.IndexOf(AffinityNames, affinity);
        if (code < 0 || !skill.Affinities.Contains(affinity))
            throw new InvalidDataException("This affinity does not match the weapon and Ash of War.");
        return id / 10000 * 10000 + (uint)code * 100 + id % 100;
    }

    private static readonly HashSet<uint> TarnishedWeapons =
        [3560000, 8530000, 13510000, 31540000, 62520000, 64530000, 66530000, 67530000];

    internal static IReadOnlyList<GearOption> Catalog(bool expansion, bool tarnished)
    {
        var options = new List<GearOption>();
        foreach (var item in EquipmentCatalog.All)
        {
            uint id = item.Id & 0x0FFFFFFF;
            if (item.Kind is EquipmentKind.Arrow or EquipmentKind.Bolt) continue;
            if (item.Kind == EquipmentKind.Talisman)
            {
                if (id < 7000 || expansion)
                    options.Add(new(item.Id, item.Name, item.Kind, 0, id < 7000 ? "Base game" : "Shadow of the Erdtree"));
                continue;
            }
            bool hand = item.Kind == EquipmentKind.Hand;
            if (hand ? id == 110000 : id < 40000) continue;
            bool edition = hand ? TarnishedWeapons.Contains(id) : id >= 5340000;
            bool dlc = hand ? Weapons.GetValueOrDefault(id)?.Expansion == true : id is >= 3000000 and < 5340000;
            if (edition && !tarnished || dlc && !expansion) continue;
            options.Add(new(item.Id, item.Name, item.Kind, item.Limit,
                edition ? "Tarnished Edition" : dlc ? "Shadow of the Erdtree" : "Base game"));
        }
        return Array.AsReadOnly(options.OrderBy(i => i.Name).ToArray());
    }
}
