using System.Globalization;

namespace Ersm.Core;

public enum EquipmentKind { Hand, Arrow, Bolt, Head, Chest, Arms, Legs, Talisman }

public enum EquipmentSlot
{
    Left1, Right1, Left2, Right2, Left3, Right3,
    Arrow1, Bolt1, Arrow2, Bolt2,
    Head = 12, Chest, Arms, Legs,
    Talisman1 = 17, Talisman2, Talisman3, Talisman4
}

public static class EquipmentSlots
{
    public static string Label(this EquipmentSlot slot) => slot switch
    {
        >= EquipmentSlot.Left1 and <= EquipmentSlot.Right3 =>
            $"{((int)slot % 2 == 0 ? "Left" : "Right")} hand {(int)slot / 2 + 1}",
        EquipmentSlot.Arrow1 => "Arrows 1",
        EquipmentSlot.Arrow2 => "Arrows 2",
        EquipmentSlot.Bolt1 => "Bolts 1",
        EquipmentSlot.Bolt2 => "Bolts 2",
        >= EquipmentSlot.Talisman1 and <= EquipmentSlot.Talisman4 => $"Talisman {(int)slot - 16}",
        _ => slot.ToString()
    };

    internal static EquipmentKind Kind(this EquipmentSlot slot) => slot switch
    {
        >= EquipmentSlot.Left1 and <= EquipmentSlot.Right3 => EquipmentKind.Hand,
        EquipmentSlot.Arrow1 or EquipmentSlot.Arrow2 => EquipmentKind.Arrow,
        EquipmentSlot.Bolt1 or EquipmentSlot.Bolt2 => EquipmentKind.Bolt,
        EquipmentSlot.Head => EquipmentKind.Head,
        EquipmentSlot.Chest => EquipmentKind.Chest,
        EquipmentSlot.Arms => EquipmentKind.Arms,
        EquipmentSlot.Legs => EquipmentKind.Legs,
        >= EquipmentSlot.Talisman1 and <= EquipmentSlot.Talisman4 => EquipmentKind.Talisman,
        _ => throw new InvalidDataException("Unknown equipment slot.")
    };
}

// Equipment.txt contains plain IDs, compatible slots, upgrade limits and names.
// Item facts cross-checked against the vanilla and DLC tables at
// https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data/items
// https://github.com/oisis/EldenRing-SaveForge/tree/main/backend/db/data
internal static class EquipmentCatalog
{
    internal sealed record Item(uint Id, EquipmentKind Kind, int Limit, string Name);
    private static readonly Dictionary<uint, Item> Items = Load();
    internal static IEnumerable<Item> All => Items.Values;

    // TrophyEquipData assigns bits in ascending ID order within each category.
    // https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#trophyequipdata-0x34
    private static readonly uint[] LegendaryWeapons =
        [2140000, 3090000, 3150000, 3170000, 4080000, 4100000, 7100000, 12200000, 16090000];
    private static readonly uint[] LegendaryTalismans = [1042, 1051, 1140, 1221, 3060, 3070, 3090, 4003];

    internal static ushort LegendaryBit(uint taggedId)
    {
        int index = (taggedId >> 28) switch
        {
            0 => Array.IndexOf(LegendaryWeapons, taggedId / 10000 * 10000),
            2 => Array.IndexOf(LegendaryTalismans, taggedId & 0x0FFFFFFF),
            _ => -1
        };
        return index < 0 ? (ushort)0 : (ushort)(1 << index);
    }

    private static Dictionary<uint, Item> Load()
    {
        using var stream = typeof(EquipmentCatalog).Assembly.GetManifestResourceStream("Ersm.Core.Equipment.txt")!;
        using var reader = new StreamReader(stream);
        var items = new Dictionary<uint, Item>();
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('|');
            var kind = Enum.Parse<EquipmentKind>(parts[1]);
            uint tag = kind switch
            {
                EquipmentKind.Hand or EquipmentKind.Arrow or EquipmentKind.Bolt => 0u,
                EquipmentKind.Talisman => 0x20000000u,
                _ => 0x10000000u
            };
            uint id = tag | uint.Parse(parts[0], CultureInfo.InvariantCulture);
            items.Add(id, new(id, kind, int.Parse(parts[2], CultureInfo.InvariantCulture), parts[3]));
        }
        return items;
    }

    internal static Item? Find(uint taggedId) =>
        Items.GetValueOrDefault(taggedId >> 28 == 0 ? taggedId / 10000 * 10000 : taggedId);

    internal static Item? Alternate(Item item)
    {
        if (item.Kind is not (EquipmentKind.Head or EquipmentKind.Chest)) return null;
        const string suffix = " (Altered)";
        bool altered = item.Name.EndsWith(suffix, StringComparison.Ordinal);
        var other = Find(altered ? item.Id - 1000 : item.Id + 1000);
        if (other?.Kind != item.Kind) return null;
        return other.Name == (altered ? item.Name[..^suffix.Length] : item.Name + suffix) ? other : null;
    }

    internal static string Describe(uint taggedId)
    {
        var item = Find(taggedId);
        if (item == null) return $"Unknown #{taggedId & 0x0FFFFFFF}";
        if (item.Kind != EquipmentKind.Hand) return item.Name;
        string affinity = (taggedId % 10000 / 100) switch
        {
            0 => "", 1 => "Heavy ", 2 => "Keen ", 3 => "Quality ", 4 => "Fire ", 5 => "Flame Art ",
            6 => "Lightning ", 7 => "Sacred ", 8 => "Magic ", 9 => "Cold ", 10 => "Poison ",
            11 => "Blood ", 12 => "Occult ", _ => "Unknown "
        };
        return $"{affinity}{item.Name}" + (item.Limit > 0 ? $" +{taggedId % 100}" : "");
    }
}
