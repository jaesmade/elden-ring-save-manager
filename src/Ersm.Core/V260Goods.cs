using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

public sealed record InventoryStack(InventoryItem Item, bool Stored, int OriginalQuantity, int Quantity, bool CanRemove)
{
    public int Limit => Stored ? Item.MaxStored : Item.MaxHeld;
    internal int OriginalLevel { get; init; }
    internal int Level { get; init; }
    internal int Links { get; init; }
    internal bool IsSpirit => Item.Category == SpiritAsh.Category;
    internal bool Regular => !IsSpirit && !Spell.All.ContainsKey(Item.Id);
    internal bool Changed => OriginalQuantity != Quantity || OriginalLevel != Level;
    internal uint GoodsId => (uint)(Item.Id + Level);
    internal uint HistoryId => 0x40000000u | GoodsId;
}

// https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#inventory
// A count describes occupied records, not the end of the array. Keep physical
// positions private and fixed for the lifetime of this hash-bound preview.
internal sealed partial class V260Goods
{
    private const int Stride = 12;
    private const int HistoryCapacity = (V260StartingHistory.HistorySize - 8) / 8;
    private const uint GoodsHandle = 0xB0000000;
    private sealed record Bag(int Offset, int Capacity, int Keys, int Used, int[] Free)
    {
        internal int Counters => Offset + 8 + (Capacity + Keys) * Stride;
        internal int Record(int index) => Offset + 4 + index * Stride;
    }

    private sealed record State(Bag Held, Bag Stored, uint Order, HashSet<uint> History,
        Dictionary<uint, uint> Refills, int RemainingBytes, ushort Trophies);
    private sealed record Row(InventoryStack Stack, int Index);
    private readonly State? _state;
    private readonly Row[] _rows = [];
    internal IReadOnlyList<InventoryStack> Inventory { get; } = [];
    internal IReadOnlyList<InventoryStack> AvailableItems { get; } = [];
    internal string? Error { get; }
    internal int Changes { get; }

    private V260Goods(string error) => Error = error;

    private V260Goods(State state, Row[] rows)
    {
        _state = state;
        _rows = rows;
        var stacks = rows.Select(r => r.Stack).ToArray();
        Inventory = Array.AsReadOnly(stacks.Where(s => s.OriginalQuantity != 0 || s.Quantity != 0).ToArray());
        AvailableItems = Array.AsReadOnly(stacks.Where(s => s.OriginalQuantity == 0 && s.Quantity == 0).ToArray());
        Changes = Inventory.Count(s => s.Changed);
    }

    internal static V260Goods Read(ReadOnlySpan<byte> entry, CharacterLayout layout)
    {
        try
        {
            var rows = new List<Row>();
            uint order = 0;
            var held = ReadBag(entry, layout, false, rows, ref order);
            var storage = ReadBag(entry, layout, true, rows, ref order);
            var history = new HashSet<uint>();
            long count = ReadInt64LittleEndian(entry[layout.HistoryOffset..]);
            if (count is < 0 or > HistoryCapacity) throw new InvalidDataException("Invalid item history size.");
            uint previous = 0;
            for (int i = 0; i < count; i++)
            {
                var record = entry[(layout.HistoryOffset + 8 + i * 8)..];
                uint id = ReadUInt32LittleEndian(record);
                if (record[4] != 1 || (i != 0 && id <= previous))
                    throw new InvalidDataException("Unrecognized item history.");
                history.Add(id);
                previous = id;
            }

            var refills = new Dictionary<uint, uint>();
            for (int pos = layout.RefillOffset + 4; pos < layout.EquippedIdsOffset; pos += 8)
            {
                uint value = ReadUInt32LittleEndian(entry[(pos + 4)..]);
                if (value > 1 || !refills.TryAdd(ReadUInt32LittleEndian(entry[pos..]), value))
                    throw new InvalidDataException("Unrecognized chest auto-refill settings.");
            }
            return new(new(held, storage, order, history, refills, entry.Length - layout.DataEnd,
                ReadUInt16LittleEndian(entry[(layout.HistoryOffset - 0x20)..])), rows.ToArray());
        }
        catch (InvalidDataException ex)
        {
            // A bad inventory must not block independent character edits.
            return new(ex.Message);
        }
    }

    private static Bag ReadBag(ReadOnlySpan<byte> entry, CharacterLayout layout, bool stored, List<Row> rows, ref uint order)
    {
        int capacity = stored ? 0x780 : 0xA80;
        int keys = stored ? 0x80 : 0x180;
        int start = stored ? layout.StorageOffset : layout.PlayerOffset + V260Inventory.InventoryCount;
        var indices = new Dictionary<uint, int>();
        var references = new HashSet<uint>();
        var handles = new HashSet<uint>();
        var free = new List<int>();
        if (!stored)
        {
            var player = entry[layout.PlayerOffset..];
            var equipped = entry[layout.EquippedIdsOffset..];
            // Check each representation separately, including dangling links.
            for (int i = 0; i < 22; i++)
            {
                references.Add(ReadUInt32LittleEndian(player[(0x280 + 4 * i)..]));
                handles.Add(ReadUInt32LittleEndian(player[(0x34C + 4 * i)..]));
            }
            for (int i = 0; i < 16; i++)
            {
                int offset = Shortcut(i);
                handles.Add(ReadUInt32LittleEndian(player[offset..]));
                references.Add(ReadUInt32LittleEndian(player[(offset + 4)..]));
                uint id = ReadUInt32LittleEndian(equipped[(0x58 + 4 * i)..]);
                if (id >> 28 == 4) handles.Add(GoodsHandle | (id & 0x0FFFFFFF));
            }
        }

        int used = 0;
        for (int section = 0; section < 2; section++)
        {
            int offset = section == 0 ? start : start + 4 + capacity * Stride;
            int size = section == 0 ? capacity : keys;
            int occupied = 0;
            for (int i = 0; i < size; i++)
            {
                var record = entry[(offset + 4 + i * Stride)..];
                uint handle = ReadUInt32LittleEndian(record);
                if (handle == 0)
                {
                    if (section == 0 && !references.Contains((uint)(keys + i))) free.Add(i);
                    continue;
                }
                occupied++;
                order = Math.Max(order, ReadUInt32LittleEndian(record[8..]));
                // Never create a duplicate or reinterpret a key item as a common stack.
                if (handle >> 28 == 0xB && (section != 0 || !indices.TryAdd(handle, i))) indices[handle] = -1;
            }
            if (ReadUInt32LittleEndian(entry[offset..]) != occupied)
                throw new InvalidDataException("Inventory counts disagree with the occupied slots.");
            if (section == 0) used = occupied;
        }

        var bag = new Bag(start, capacity, keys, used, free.ToArray());
        if (ReadUInt32LittleEndian(entry[bag.Counters..]) >= capacity + keys)
            throw new InvalidDataException("Invalid inventory slot counter.");
        order = Math.Max(order, ReadUInt32LittleEndian(entry[(bag.Counters + 4)..]));
        var catalog = stored ? InventoryCatalog.Items : InventoryCatalog.Items.Concat(Spell.Goods);
        foreach (var item in catalog)
        {
            uint handle = GoodsHandle | (uint)item.Id;
            bool unlinked = !handles.Contains(handle);
            if (!indices.TryGetValue(handle, out int index))
            {
                if (unlinked) rows.Add(new(new(item, stored, 0, 0, true), -1));
                continue;
            }
            if (index < 0) continue;
            int quantity = ReadInt32LittleEndian(entry[(bag.Record(index) + 4)..]);
            if (quantity < 1 || quantity > (stored ? item.MaxStored : item.MaxHeld)) continue;
            bool removable = unlinked && !references.Contains((uint)(keys + index));
            rows.Add(new(new(item, stored, quantity, quantity, removable), index));
        }
        ReadSpirits(entry, layout, bag, stored, indices, handles, references, rows);
        return bag;
    }

    internal V260Goods Set(int id, bool stored, int quantity, int level = 0)
    {
        if (_state == null) throw new InvalidDataException(Error);
        int index = Array.FindIndex(_rows, r => r.Stack.Item.Id == id && r.Stack.Stored == stored);
        if (index < 0) throw new InvalidDataException("Unsupported, ambiguous or invalid item stack.");
        var row = _rows[index];
        var stack = row.Stack;
        if (quantity == 0 && !stack.CanRemove)
            throw new InvalidDataException("Unequip this item in game before removing it.");
        if (quantity < 0 || quantity > stack.Limit)
            throw new InvalidDataException($"{stack.Item.Name} has a stack limit of {stack.Limit}.");
        if (level < 0 || level > (stack.IsSpirit && quantity > 0 ? 10 : 0))
            throw new InvalidDataException("Invalid item upgrade level.");
        if (quantity == stack.Quantity && level == stack.Level) return this;

        var rows = (Row[])_rows.Clone();
        rows[index] = row with { Stack = stack with { Quantity = quantity, Level = level } };
        var draft = new V260Goods(_state, rows);
        var bag = stored ? _state.Stored : _state.Held;
        if (draft.Inventory.Count(s => s.Stored == stored && s.Quantity > 0)
            > bag.Free.Length + draft.Inventory.Count(s => s.Stored == stored && s.OriginalQuantity > 0))
            throw new InvalidDataException(stored ? "The storage chest is full." : "The carried inventory is full.");
        return draft;
    }

    internal int GearPosition(int number)
    {
        if (_state == null) throw new InvalidDataException(Error);
        if (number >= _state.Held.Free.Length)
            throw new InvalidDataException("No free carried equipment slots.");
        return _state.Held.Keys + _state.Held.Free[number];
    }

    private IEnumerable<uint> Acquisitions()
    {
        foreach (var s in Inventory.Where(s => s.Changed && s.Quantity > 0))
        {
            if (s.OriginalQuantity == 0 && s.Level > 0) yield return 0x40000000u | (uint)s.Item.Id;
            if (s.OriginalQuantity == 0 || s.IsSpirit) yield return s.HistoryId;
        }
    }

    internal void CheckCapacity(EquipmentDraft gear)
    {
        var handles = gear.HeldAdditions;
        var additions = Inventory.Where(s => s.OriginalQuantity == 0).ToArray();
        var ids = Acquisitions().Union(gear.Acquisitions).ToArray();
        if (ids.Length == 0 && handles.Length == 0) return;
        if (_state == null) throw new InvalidDataException(Error);
        int held = additions.Count(s => !s.Stored) - Inventory.Count(s => !s.Stored && s.Quantity == 0);
        if (handles.Length + Math.Max(held, 0) > _state.Held.Free.Length)
            throw new InvalidDataException("Not enough carried slots for gear, returned Ashes and goods.");
        if ((ulong)_state.Order + (uint)(handles.Length + additions.Length) > uint.MaxValue)
            throw new InvalidDataException("Item acquisition order is full.");
        int refillGrowth = additions.Where(s => s.Regular && !_state.Refills.ContainsKey(s.HistoryId))
            .DistinctBy(s => s.Item.Id).Count() * 8;
        if (refillGrowth + gear.Growth > _state.RemainingBytes)
            throw new InvalidDataException("Not enough space in the character slot for equipment and chest settings.");
        if (ids.Count(id => !_state.History.Contains(id)) > HistoryCapacity - _state.History.Count)
            throw new InvalidDataException("Item history is full.");
    }
}
