namespace Ersm.Core;

public sealed record EquipmentPiece
{
    public uint Handle { get; internal init; }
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
    public bool Changed => Slot != OriginalSlot || TaggedId != OriginalId;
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
    public IReadOnlyList<EquipmentPiece> Pieces { get; }
    public string? Error { get; }
    public int Changes => Pieces.Count(p => p.Changed);
    public int SavedPeak { get; }
    public int Peak => Pieces.Where(p => p.MaxUpgrade > 0 && p.TaggedId != p.OriginalId)
        .Select(p => p.MaxUpgrade == 10 ? p.Upgrade * 5 / 2 : p.Upgrade).Append(SavedPeak).Max();
    internal IEnumerable<uint> ArmorHistory => Pieces
        .Where(p => p.TaggedId != p.OriginalId && p.TaggedId >> 28 == 1).Select(p => p.TaggedId);

    private EquipmentDraft(EquipmentPiece[] pieces, int peak, int talismanSlots, string? error = null)
    {
        _pieces = pieces;
        Pieces = Array.AsReadOnly(pieces);
        SavedPeak = peak;
        _talismanSlots = talismanSlots;
        Error = error;
    }

    public IReadOnlyList<EquipmentSlot> CompatibleSlots(uint handle)
    {
        var piece = _pieces[Find(handle)];
        // Reorder already equipped talismans without introducing or removing
        // effects, or changing the number of unlocked slots.
        if (piece.Stored || (piece.Kind == EquipmentKind.Talisman && piece.Slot == null)) return [];
        return Enum.GetValues<EquipmentSlot>().Where(s => s.Kind() == piece.Kind
            && (piece.Kind != EquipmentKind.Talisman || (int)s - 17 < _talismanSlots)).ToArray();
    }

    private int Find(uint handle)
    {
        if (Error != null) throw new InvalidDataException(Error);
        int index = Array.FindIndex(_pieces, p => p.Handle == handle);
        if (index < 0) throw new InvalidDataException("Choose a supported item owned by this character.");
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
        return new(next, SavedPeak, _talismanSlots);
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
        return new(next, SavedPeak, _talismanSlots);
    }

    internal EquipmentDraft Reset() => Changes == 0 ? this :
        new(_pieces.Select(p => p with { Slot = p.OriginalSlot, TaggedId = p.OriginalId }).ToArray(), SavedPeak, _talismanSlots);
}
