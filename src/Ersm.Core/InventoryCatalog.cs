namespace Ersm.Core;

// Id is the plain EquipParamGoods row ID. AutoRefill is the first-acquisition
// default only. A save can already have a different preference for that item.
public sealed record InventoryItem(int Id, string Name, string Category, int MaxHeld, int MaxStored, bool AutoRefill);

public static class InventoryCatalog
{
    // Base game, stackable goods only. Exclude quest items, containers and
    // crafted pots and perfumes with shared capacity, and Remembrances.
    // IDs, stack limits and vanilla autoReplenishType checked against
    // https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data/items/Goods
    // https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/data/auto_refill_defaults.json
    // https://github.com/oisis/EldenRing-SaveForge/blob/main/backend/db/data/game_limits_generated.go
    public static IReadOnlyList<InventoryItem> Items { get; } =
    [
        .. Numbered(Rune(2900, "Golden Rune"), 13),
        Rune(2913, "Numen's Rune"),
        .. Numbered(Rune(2914, "Hero's Rune"), 5),
        Rune(2919, "Lord's Rune"),

        .. Numbered(Upgrade(10100, "Smithing Stone"), 8),
        Upgrade(10140, "Ancient Dragon Smithing Stone"),
        .. Numbered(Upgrade(10160, "Somber Smithing Stone"), 8),
        Upgrade(10200, "Somber Smithing Stone [9]"),
        Upgrade(10168, "Somber Ancient Dragon Smithing Stone"),
        .. Numbered(Upgrade(10900, "Grave Glovewort"), 9),
        Upgrade(10909, "Great Grave Glovewort"),
        .. Numbered(Upgrade(10910, "Ghost Glovewort"), 9),
        Upgrade(10919, "Great Ghost Glovewort"),

        Consumable(190, "Rune Arc", 99, 600),
        Consumable(810, "Rowa Raisin", 30, 600),
        Consumable(811, "Sweet Raisin", 30, 600),
        Consumable(812, "Frozen Raisin", 30, 600),
        Consumable(820, "Boiled Crab", 99, 600),
        Consumable(830, "Boiled Prawn", 99, 600),
        Consumable(1100, "Pickled Turtle Neck", 10, 999),
        Consumable(1110, "Immunizing Cured Meat", 10, 999),
        Consumable(1120, "Invigorating Cured Meat", 10, 999),
        Consumable(1130, "Clarifying Cured Meat", 10, 999),
        Consumable(1140, "Dappled Cured Meat", 10, 999),
        Consumable(1150, "Spellproof Dried Liver", 5, 999),
        Consumable(1160, "Fireproof Dried Liver", 5, 999),
        Consumable(1170, "Lightningproof Dried Liver", 5, 999),
        Consumable(1180, "Holyproof Dried Liver", 5, 999),
        Consumable(1190, "Silver-Pickled Fowl Foot", 10, 999),
        Consumable(1200, "Gold-Pickled Fowl Foot", 10, 999),
        Consumable(1210, "Exalted Flesh", 10, 999),
        Consumable(1235, "Raw Meat Dumpling", 3, 999),
        Consumable(1290, "Starlight Shards", 10, 999),
        Consumable(1310, "Immunizing White Cured Meat", 10, 999),
        Consumable(1320, "Invigorating White Cured Meat", 10, 999),
        Consumable(1330, "Clarifying White Cured Meat", 10, 999),
        Consumable(1340, "Dappled White Cured Meat", 10, 999),
        Consumable(2020, "Rainbow Stone", 99, 600),
        Consumable(2030, "Glowstone", 99, 600),
        Consumable(2050, "Grace Mimic", 99, 600),
        Consumable(2100, "Soft Cotton", 99, 600),
        Consumable(2120, "Soap", 99, 600),
        Consumable(3310, "Warming Stone", 10, 600),
        Consumable(3311, "Frenzyflame Stone", 10, 600),
        Consumable(3320, "Scriptstone", 10, 600),
        Consumable(3350, "Bewitching Branch", 10, 600),

        Bolus(900, "Neutralizing Boluses"),
        Bolus(910, "Stanching Boluses"),
        Bolus(920, "Thawfrost Boluses"),
        Bolus(930, "Stimulating Boluses"),
        Bolus(940, "Preserving Boluses"),
        Bolus(950, "Rejuvenating Boluses"),
        Bolus(960, "Clarifying Boluses"),

        Grease(1400, "Fire Grease", 10),
        Grease(1410, "Lightning Grease", 10),
        Grease(1420, "Magic Grease", 10),
        Grease(1430, "Holy Grease", 10),
        Grease(1440, "Blood Grease", 10),
        Grease(1450, "Soporific Grease", 10),
        Grease(1460, "Poison Grease", 10),
        Grease(1470, "Freezing Grease", 10),
        Grease(1480, "Dragonwound Grease", 10),
        Grease(1490, "Rot Grease", 10),
        Grease(1500, "Drawstring Fire Grease", 30),
        Grease(1510, "Drawstring Lightning Grease", 30),
        Grease(1520, "Drawstring Magic Grease", 30),
        Grease(1530, "Drawstring Holy Grease", 30),
        Grease(1540, "Drawstring Blood Grease", 30),
        Grease(1550, "Drawstring Soporific Grease", 30),
        Grease(1560, "Drawstring Poison Grease", 30),
        Grease(1590, "Drawstring Rot Grease", 30),
        Grease(1690, "Shield Grease", 10),

        Throwable(1700, "Throwing Dagger", 40),
        Throwable(1710, "Bone Dart", 40),
        Throwable(1720, "Poisonbone Dart", 40),
        Throwable(1730, "Kukri", 30),
        Throwable(1740, "Crystal Dart", 40),
        Throwable(1750, "Fan Daggers", 40),
        Throwable(1830, "Explosive Stone", 20),
        Throwable(1831, "Explosive Stone Clump", 20),
        Throwable(1840, "Poisoned Stone", 20),
        Throwable(1841, "Poisoned Stone Clump", 20),
        Throwable(3030, "Cuckoo Glintstone", 10),
        Throwable(3050, "Glintstone Scrap", 10),
        Throwable(3051, "Large Glintstone Scrap", 10),
        Throwable(3060, "Gravity Stone Fan", 10),
        Throwable(3070, "Gravity Stone Chunk", 10),

        Crafting(1760, "Ruin Fragment"),
        Crafting(15000, "Sliver of Meat"),
        Crafting(15010, "Beast Liver"),
        Crafting(15020, "Lump of Flesh"),
        Crafting(15030, "Beast Blood"),
        Crafting(15040, "Old Fang"),
        Crafting(15050, "Budding Horn"),
        Crafting(15060, "Flight Pinion"),
        Crafting(15080, "Four-Toed Fowl Foot"),
        Crafting(15090, "Turtle Neck Meat"),
        Crafting(15100, "Human Bone Shard"),
        Crafting(15110, "Great Dragonfly Head"),
        Crafting(15120, "Slumbering Egg"),
        Crafting(15130, "Crab Eggs"),
        Crafting(15140, "Land Octopus Ovary"),
        Crafting(15150, "Miranda Powder"),
        Crafting(15160, "Strip of White Flesh"),
        Crafting(15340, "Thin Beast Bones"),
        Crafting(15341, "Hefty Beast Bone"),
        Crafting(15400, "String"),
        Crafting(15410, "Living Jar Shard"),
        Crafting(15420, "Albinauric Bloodclot"),
        Crafting(15430, "Stormhawk Feather"),
        Crafting(20650, "Poisonbloom"),
        Crafting(20651, "Trina's Lily"),
        Crafting(20652, "Fulgurbloom"),
        Crafting(20653, "Miquella's Lily"),
        Crafting(20654, "Grave Violet"),
        Crafting(20660, "Faded Erdleaf Flower"),
        Crafting(20680, "Erdleaf Flower"),
        Crafting(20681, "Altus Bloom"),
        Crafting(20682, "Fire Blossom"),
        Crafting(20683, "Golden Sunflower"),
        Crafting(20685, "Tarnished Golden Sunflower"),
        Crafting(20690, "Herba"),
        Crafting(20691, "Arteria Leaf"),
        Crafting(20710, "Dewkissed Herba"),
        Crafting(20720, "Rowa Fruit"),
        Crafting(20721, "Golden Rowa"),
        Crafting(20722, "Rimed Rowa"),
        Crafting(20723, "Bloodrose"),
        Crafting(20740, "Eye of Yelough"),
        Crafting(20750, "Crystal Bud"),
        Crafting(20751, "Rimed Crystal Bud"),
        Crafting(20753, "Sacramental Bud"),
        Crafting(20760, "Mushroom"),
        Crafting(20761, "Melted Mushroom"),
        Crafting(20770, "Toxic Mushroom"),
        Crafting(20775, "Root Resin"),
        Crafting(20780, "Cracked Crystal"),
        Crafting(20795, "Sanctuary Stone"),
        Crafting(20800, "Nascent Butterfly"),
        Crafting(20801, "Aeonian Butterfly"),
        Crafting(20802, "Smoldering Butterfly"),
        Crafting(20810, "Silver Firefly"),
        Crafting(20811, "Gold Firefly"),
        Crafting(20812, "Glintstone Firefly"),
        Crafting(20820, "Golden Centipede"),
        Crafting(20825, "Silver Tear Husk"),
        Crafting(20830, "Gold-Tinged Excrement"),
        Crafting(20831, "Blood-Tainted Excrement"),
        Crafting(20840, "Cave Moss"),
        Crafting(20841, "Budding Cave Moss"),
        Crafting(20842, "Crystal Cave Moss"),
        Crafting(20845, "Yellow Ember"),
        Crafting(20850, "Volcanic Stone"),
        Crafting(20852, "Formic Rock"),
        Crafting(20855, "Gravel Stone")
    ];

    private static IEnumerable<InventoryItem> Numbered(InventoryItem first, int count)
    {
        for (int i = 0; i < count; i++)
            yield return first with { Id = first.Id + i, Name = $"{first.Name} [{i + 1}]" };
    }

    private static InventoryItem Rune(int id, string name) => new(id, name, "Runes", 99, 600, false);
    private static InventoryItem Upgrade(int id, string name) => new(id, name, "Upgrade materials", 999, 999, false);
    private static InventoryItem Consumable(int id, string name, int held, int stored) =>
        new(id, name, "Consumables", held, stored, true);
    private static InventoryItem Bolus(int id, string name) => new(id, name, "Boluses", 99, 600, true);
    private static InventoryItem Grease(int id, string name, int held) => new(id, name, "Greases", held, 600, true);
    private static InventoryItem Throwable(int id, string name, int held) => new(id, name, "Throwables", held, 600, true);
    private static InventoryItem Crafting(int id, string name) => new(id, name, "Crafting materials", 999, 999, true);
}
