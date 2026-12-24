namespace Ersm.Core;

// The option code, inventory handle and acquisition history ID are different
// representations of the same selection. Class support stays in the start catalogue.
internal sealed record V260Keepsake(string Name, uint ItemId, uint Quantity, uint Order, V260Keepsake.Placement Slot)
{
    internal enum Placement { None, Talisman, QuickItem, Carried, KeyItem }
    internal const byte CrackedPot = 5;
    internal uint Handle => ItemId | (Slot == Placement.Talisman ? 0xA0000000u : 0xB0000000u);
    internal uint HistoryId => ItemId | (Slot == Placement.Talisman ? 0x20000000u : 0x40000000u);

    // Indexed by saved code. Order is the acquisition order of the final
    // item, including key items in their separate list.
    private static readonly V260Keepsake[] Starts =
    [
        new("None", 0, 0, 0, Placement.None),
        new("Crimson Amber Medallion", 1000, 1, 455, Placement.Talisman),
        new("Lands Between Rune", 2990, 1, 1235, Placement.QuickItem),
        new("Golden Seed", 10010, 1, 457, Placement.Carried),
        new("Fanged Imp Ashes", 203000, 1, 491, Placement.QuickItem),
        new("Cracked Pot", 9500, 3, 729, Placement.KeyItem),
        new("Stonesword Key", 8000, 2, 897, Placement.KeyItem),
        new("Bewitching Branch", 3350, 5, 593, Placement.QuickItem),
        new("Boiled Prawn", 830, 5, 627, Placement.QuickItem),
        new("Shabriri's Woe", 6050, 1, 389, Placement.Talisman)
    ];

    internal static V260Keepsake FromCode(byte code) => code < Starts.Length ? Starts[code]
        : throw new InvalidDataException($"Unverified starting keepsake code {code}.");
}
