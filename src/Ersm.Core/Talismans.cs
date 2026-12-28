using System.Numerics;

namespace Ersm.Core;

public sealed partial class EquipmentDraft
{
    private byte SavedTalismanBits => _pool?.SavedTalismanBits ?? 0;
    private byte TalismanBits { get; }
    public int SavedLegendaryTalismanCount => BitOperations.PopCount(SavedTalismanBits);
    public int LegendaryTalismanCount => BitOperations.PopCount(TalismanBits);
    public IReadOnlyList<GearOption> MissingLegendaryTalismans => Catalog
        .Where(o => o.Kind == EquipmentKind.Talisman && o.IsLegendary && !Pieces.Any(p => p.TaggedId == o.Id))
        .ToArray();

    private static uint TalismanHandle(uint taggedId) => 0xA0000000u | (taggedId & 0x0FFFFFFF);

    // Variants sharing a slot restriction, including expansion upgrades with
    // unrelated IDs. Graven-School and Graven-Mass can be worn together.
    private static uint Family(uint id) => id switch
    {
        7000 => 1000, 7010 => 1010, 7020 => 1020, 7030 => 1150,
        7040 => 1160, 7050 => 1170, 7060 => 1180, 7080 => 1200,
        7090 => 4010, 7100 => 4020, 7110 => 4030, 7120 => 4040, 7130 => 4050,
        7140 => 5000, 7150 => 5010, 8070 => 2100, 8190 => 3070, 6090 => 6080,
        3001 => id,
        _ => id / 10 * 10
    };

    private static bool Conflicts(uint a, uint b) => Family(a) == Family(b)
        || (a == 8240 && b is 4060 or 4070 or 4110 or 8010)
        || (b == 8240 && a is 4060 or 4070 or 4110 or 8010);

    private bool CanWear(uint id, EquipmentSlot target) => !Pieces.Any(p => p.Kind == EquipmentKind.Talisman
        && p.Slot.HasValue && p.Slot != target && Conflicts(id, p.Id));

    internal EquipmentDraft ReplaceTalisman(uint key, uint catalogId)
    {
        int index = Find(key);
        var item = _pieces[index];
        if (item.Kind != EquipmentKind.Talisman || item.Quantity != 1 ||
            !Catalog.Any(o => o.Id == catalogId && o.Kind == EquipmentKind.Talisman))
            throw new InvalidDataException("Choose a single talisman and an available replacement.");
        if (catalogId == item.TaggedId) return this;
        if (Pieces.Any(p => p.Stored == item.Stored && p.TaggedId == catalogId))
            throw new InvalidDataException("That talisman is already in this inventory.");
        if (item.Slot is { } slot && !CanWear(catalogId & 0x0FFFFFFF, slot))
            throw new InvalidDataException("Unequip the conflicting talisman before replacing this one.");
        var next = (EquipmentPiece[])_pieces.Clone();
        next[index] = item with { TaggedId = catalogId, Handle = TalismanHandle(catalogId) };
        return new(next, SavedPeak, _talismanSlots, _pool);
    }

    internal EquipmentDraft UnequipTalisman(uint key)
    {
        int index = Find(key);
        var item = _pieces[index];
        if (item.Kind != EquipmentKind.Talisman || item.Slot == null)
            throw new InvalidDataException("Choose an equipped talisman.");
        var next = (EquipmentPiece[])_pieces.Clone();
        next[index] = item with { Slot = null };
        return new(next, SavedPeak, _talismanSlots, _pool);
    }

    internal TalismanEffects EquippedEffects()
    {
        var effects = TalismanEffects.None;
        foreach (var p in Pieces)
            if (p.Kind == EquipmentKind.Talisman && p.Slot != null)
                effects = effects.With(p.Id);
        return effects;
    }

    internal void CheckMemory()
    {
        if (_pool?.UsesExtraMemory == true
            && Pieces.Any(p => p.OriginalSlot.HasValue && p.OriginalId == (0x20000000u | 1140))
            && !Pieces.Any(p => p.Slot.HasValue && p.TaggedId == (0x20000000u | 1140)))
            throw new InvalidDataException("Clear the extra spell slots in game before removing Moon of Nokstella.");
    }
}

// Only attributes contributing to serialized resource bars are adjusted.
// The game derives the other bonuses from equipped IDs, not base attributes.
// https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/data/equip_stat_bonus.json
// https://eldenring.wiki.gg/wiki/Health
// https://eldenring.wiki.gg/wiki/FP
// https://eldenring.wiki.gg/wiki/Stamina
internal readonly record struct TalismanEffects(int Vigor, int Mind, int Endurance,
    decimal Hp, decimal Fp, decimal Stamina, bool CrimsonAmber)
{
    internal static TalismanEffects None => new(0, 0, 0, 1m, 1m, 1m, false);

    internal TalismanEffects With(uint id) => id switch
    {
        1000 => this with { Hp = Hp * 1.06m, CrimsonAmber = true },
        1001 => this with { Hp = Hp * 1.07m },
        1002 => this with { Hp = Hp * 1.08m },
        7000 => this with { Hp = Hp * 1.10m },
        1010 => this with { Fp = Fp * 1.07m },
        1011 => this with { Fp = Fp * 1.09m },
        1012 => this with { Fp = Fp * 1.11m },
        7010 => this with { Fp = Fp * 1.125m },
        1020 => this with { Stamina = Stamina * 1.11m },
        1021 => this with { Stamina = Stamina * 1.13m },
        1022 => this with { Stamina = Stamina * 1.15m },
        7020 => this with { Stamina = Stamina * 1.17m },
        1040 => this with { Hp = Hp * 1.03m, Stamina = Stamina * 1.07m },
        1041 => this with { Hp = Hp * 1.035m, Stamina = Stamina * 1.085m },
        1042 => this with { Hp = Hp * 1.04m, Stamina = Stamina * 1.10m },
        1050 => this with { Vigor = 3, Endurance = 3 },
        1051 => this with { Vigor = 5, Endurance = 5 },
        1220 => this with { Mind = 3 },
        1221 => this with { Mind = 5 },
        3080 => this with { Hp = Hp * 0.85m },
        _ => this
    };
}
