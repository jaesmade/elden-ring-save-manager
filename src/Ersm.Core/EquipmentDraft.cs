using System.Numerics;

namespace Ersm.Core;

public sealed record EquipmentPiece
{
    public uint Handle { get; internal init; }
    // Talismans use the same direct handle in both bags. Keep selection
    // stable by physical position, even when replacing the item in place.
    public uint EditKey => Kind == EquipmentKind.Talisman
        ? 0xD0000000u | (Stored ? 0x10000u : 0) | (uint)Index : Handle;
    public uint Quantity { get; internal init; } = 1;
    public int Index { get; internal init; }
    public bool Stored { get; internal init; }
    public EquipmentKind Kind { get; internal init; }
    public EquipmentSlot? OriginalSlot { get; internal init; }
    public EquipmentSlot? Slot { get; internal init; }
    public int MaxUpgrade { get; internal init; }
    public int Upgrade => Kind == EquipmentKind.Hand ? (int)(Id % 100) : 0;
    public uint Id => TaggedId & 0x0FFFFFFF;
    public string Name => EquipmentCatalog.Describe(TaggedId);
    public string OriginalName => EquipmentCatalog.Describe(OriginalId);
    public string? Alternate => EquipmentCatalog.Alternate(EquipmentCatalog.Find(TaggedId)!)?.Name;
    public string Location => Slot?.Label() ?? (Stored ? "Storage" : "Carried");
    public string OriginalLocation => OriginalSlot?.Label() ?? (Stored ? "Storage" : "Carried");
    public bool Added { get; internal init; }
    internal bool NewRecord => Added && Kind != EquipmentKind.Talisman;
    public uint AshId { get; internal init; }
    public string AshName => Infusions.Name(AshId);
    public string Affinity => Kind == EquipmentKind.Hand ? Infusions.Affinity(Id) : "Standard";
    public string SavedAsh => Infusions.Name(OriginalAshId);
    public string ChangeSummary => Added ? "New item" : $"Was  {OriginalName}  ·  {OriginalLocation}" +
        (OriginalAshId != AshId ? $"  ·  {SavedAsh}" : "");
    public bool Changed => Added || Slot != OriginalSlot || TaggedId != OriginalId || AshId != OriginalAshId;
    internal uint OriginalAshId { get; init; }
    internal uint OriginalGem { get; init; }
    internal uint GemHandle { get; init; }
    internal bool SharedGem { get; init; }
    internal bool NewAsh => AshId != 0 && AshId != OriginalAshId;
    public bool ReleasesAsh => OriginalGem != 0 && AshId != OriginalAshId;
    internal uint OriginalId { get; init; }
    internal uint TaggedId { get; init; }
    internal int RecordOffset { get; init; }
    internal uint ProfileTag => Handle & 0xF0000000 | (Id & 0x7FFFFF);

    internal EquipmentPiece() { }
}

// Each immutable draft keeps its physical inventory positions. Two weapons
// with the same name and level still have independent handles and links.
public sealed partial class EquipmentDraft
{
    private readonly int _talismanSlots;
    private readonly EquipmentPiece[] _pieces;
    private readonly EquipmentPool? _pool;
    public IReadOnlyList<GearOption> Catalog => _pool?.Catalog ?? [];
    public IReadOnlyList<EquipmentPiece> Pieces { get; }
    public string? Error { get; }
    public int Changes => Pieces.Count(p => p.Changed);
    public int SavedPeak { get; }
    private ushort SavedLegendaryBits => _pool?.SavedLegendaryBits ?? 0;
    private ushort LegendaryBits { get; }
    public int SavedLegendaryCount => BitOperations.PopCount(SavedLegendaryBits & 0x1FFu);
    public int LegendaryCount => BitOperations.PopCount(LegendaryBits & 0x1FFu);

    // A sold weapon still counts toward trophy progress. Only current
    // ownership (including storage and pending additions) skips a copy.
    public IReadOnlyList<GearOption> MissingLegendaryArmaments
    {
        get
        {
            var owned = Pieces.Where(p => p.Kind == EquipmentKind.Hand).Select(p => p.Id / 10000 * 10000).ToHashSet();
            return Catalog.Where(o => o.Kind == EquipmentKind.Hand && o.IsLegendary && !owned.Contains(o.Id)).ToArray();
        }
    }

    public int Peak => Pieces.Where(p => p.MaxUpgrade > 0 && p.TaggedId != p.OriginalId)
        .Select(p => p.MaxUpgrade == 10 ? p.Upgrade * 5 / 2 : p.Upgrade).Append(SavedPeak).Max();
    internal IEnumerable<uint> Acquisitions => Pieces
        .Where(p => p.Added || (p.TaggedId != p.OriginalId && p.TaggedId >> 28 is 1 or 2))
        .Select(p => p.Kind == EquipmentKind.Hand ? p.Id / 10000 * 10000 : p.TaggedId)
        .Concat(Pieces.Where(p => p.NewAsh).Select(p => 0x80000000 | p.AshId));
    internal uint[] HeldAdditions => Pieces.Where(p => p.Added).Select(p => p.Handle)
        .Concat(Pieces.Where(p => p.ReleasesAsh).Select(p => p.OriginalGem)).ToArray();
    internal int Growth => Pieces.Where(p => p.NewRecord).Sum(p => p.Kind == EquipmentKind.Hand ? 13 : 8);

    internal EquipmentExpansion? Expansion(CharacterLayout layout, int refillGrowth) =>
        _pieces.Any(p => p.NewRecord || p.NewAsh) ? new(_pool!, _pieces, layout, refillGrowth) : null;

    private EquipmentDraft(EquipmentPiece[] pieces, int peak, int talismanSlots, EquipmentPool? pool, string? error = null)
    {
        _pool = pool;
        LegendaryBits = SavedLegendaryBits;
        TalismanBits = SavedTalismanBits;
        int next = pieces.Count(p => p.NewRecord);
        for (int i = 0; i < pieces.Length; i++)
        {
            var p = pieces[i];
            if (p.Kind == EquipmentKind.Talisman)
            {
                if (p.Added || p.OriginalId != p.TaggedId)
                    TalismanBits |= (byte)EquipmentCatalog.LegendaryBit(p.TaggedId);
            }
            else if (p.Added) LegendaryBits |= EquipmentCatalog.LegendaryBit(p.TaggedId);
            uint link = p.NewAsh ? pool!.Next(next++, 0xC0000000) : p.AshId == 0 ? 0 : p.OriginalGem;
            if (p.GemHandle != link) pieces[i] = p with { GemHandle = link };
        }
        _pieces = pieces;
        Pieces = Array.AsReadOnly(pieces);
        SavedPeak = peak;
        _talismanSlots = talismanSlots;
        Error = error;
    }

    public IReadOnlyList<EquipmentSlot> CompatibleSlots(uint handle)
    {
        var piece = _pieces[Find(handle)];
        if (piece.Stored) return [];
        return Enum.GetValues<EquipmentSlot>().Where(s => s.Kind() == piece.Kind
            && (piece.Kind != EquipmentKind.Talisman || ((int)s - 17 < _talismanSlots
                && (piece.Slot != null || CanWear(piece.Id, s))))).ToArray();
    }

    private int Find(uint handle)
    {
        if (Error != null) throw new InvalidDataException(Error);
        int index = Array.FindIndex(_pieces, p => p.EditKey == handle || p.Handle == handle);
        if (index < 0) throw new InvalidDataException("Choose a supported item owned by this character.");
        if (handle >> 28 == 10 && Array.FindLastIndex(_pieces, p => p.Handle == handle) != index)
            throw new InvalidDataException("Choose a specific talisman by inventory position.");
        return index;
    }

    internal EquipmentDraft Equip(uint handle, EquipmentSlot target)
    {
        if (!CompatibleSlots(handle).Contains(target))
            throw new InvalidDataException("That item cannot be equipped in this slot.");
        int index = Find(handle);
        var piece = _pieces[index];
        if (piece.Slot == target) return this;
        var next = (EquipmentPiece[])_pieces.Clone();
        int displaced = Array.FindIndex(next, p => p.Slot == target);
        if (displaced >= 0) next[displaced] = next[displaced] with { Slot = piece.Slot };
        next[index] = piece with { Slot = target };
        return new(next, SavedPeak, _talismanSlots, _pool);
    }

    internal EquipmentDraft Upgrade(uint handle, int level)
    {
        int index = Find(handle);
        var piece = _pieces[index];
        if (piece.MaxUpgrade == 0 || level < 0 || level > piece.MaxUpgrade)
            throw new InvalidDataException("Choose a valid level for an upgradeable weapon.");
        return ChangeId(index, piece.TaggedId - (uint)piece.Upgrade + (uint)level);
    }

    internal EquipmentDraft Alter(uint handle)
    {
        int index = Find(handle);
        var item = EquipmentCatalog.Find(_pieces[index].TaggedId)!;
        var variant = EquipmentCatalog.Alternate(item)
            ?? throw new InvalidDataException("No matching armor variant is available.");
        return ChangeId(index, variant.Id);
    }

    private EquipmentDraft ChangeId(int index, uint id)
    {
        var next = (EquipmentPiece[])_pieces.Clone();
        next[index] = next[index] with { TaggedId = id };
        return new(next, SavedPeak, _talismanSlots, _pool);
    }

    internal EquipmentDraft Add(uint id, int inventoryIndex)
    {
        var option = Catalog.FirstOrDefault(p => p.Id == id)
            ?? throw new InvalidDataException("This equipment is not available for this character.");
        bool talisman = option.Kind == EquipmentKind.Talisman;
        if (talisman && Pieces.Any(p => !p.Stored && p.TaggedId == id))
            throw new InvalidDataException("This talisman is already in carried inventory.");
        uint type = option.Kind == EquipmentKind.Hand ? 0x80000000u : 0x90000000u;
        var piece = new EquipmentPiece
        {
            Handle = talisman ? TalismanHandle(id) : _pool!.Next(Pieces.Count(p => p.NewRecord), type),
            Index = inventoryIndex, Kind = option.Kind,
            OriginalId = id, TaggedId = id, MaxUpgrade = option.MaxUpgrade, Added = true
        };
        return new([.. _pieces, piece], SavedPeak, _talismanSlots, _pool);
    }

    public IReadOnlyList<WeaponSkill> CompatibleSkills(uint handle)
    {
        var piece = _pieces[Find(handle)];
        if (piece.Kind != EquipmentKind.Hand || piece.SharedGem) return [];
        var skills = Infusions.Skills(piece.Id, _pool!.Expansion);
        return skills.Any(s => s.Id == piece.OriginalAshId) ? skills : [];
    }

    internal EquipmentDraft Infuse(uint handle, uint ashId, string affinity)
    {
        int index = Find(handle);
        var skill = CompatibleSkills(handle).FirstOrDefault(s => s.Id == ashId)
            ?? throw new InvalidDataException("This Ash of War is incompatible with the weapon.");
        var next = (EquipmentPiece[])_pieces.Clone();
        var piece = next[index];
        next[index] = piece with { AshId = ashId, TaggedId = Infusions.Infuse(piece.Id, skill, affinity) };
        return new(next, SavedPeak, _talismanSlots, _pool);
    }

    internal EquipmentDraft Reset() => Changes == 0 ? this :
        new(_pieces.Where(p => !p.Added).Select(p => p with
        {
            Handle = p.Kind == EquipmentKind.Talisman ? TalismanHandle(p.OriginalId) : p.Handle,
            Slot = p.OriginalSlot, TaggedId = p.OriginalId, AshId = p.OriginalAshId
        }).ToArray(), SavedPeak, _talismanSlots, _pool);
}
