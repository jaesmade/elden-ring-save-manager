using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

internal sealed partial class V260Goods
{
    internal int Write(Span<byte> entry, CharacterLayout layout, int slot, List<(int Start, int Length)> ranges,
        EquipmentDraft gear)
    {
        var handles = gear.HeldAdditions;
        if (Changes == 0 && handles.Length == 0 && !gear.Acquisitions.Any()) return 0;
        int start = Entry(slot);
        uint order = _state!.Order;
        WriteBag(entry, start, _state.Held, false, ref order, ranges, handles);
        WriteBag(entry, start, _state.Stored, true, ref order, ranges, []);
        WriteSpiritLinks(entry, layout, start, ranges);
        if (Trophies != SavedTrophies)
        {
            int offset = layout.HistoryOffset - 0x20;
            WriteUInt16LittleEndian(entry[offset..], Trophies);
            ranges.Add((start + offset, 2));
        }

        // An item added in both places still has just one history and refill record.
        var additions = Inventory.Where(s => s.OriginalQuantity == 0).DistinctBy(s => s.Item.Id).ToArray();
        var newHistory = Acquisitions().Union(gear.Acquisitions).Except(_state.History).ToArray();
        if (newHistory.Length != 0)
        {
            int offset = layout.HistoryOffset;
            var history = entry.Slice(offset, V260StartingHistory.HistorySize);
            int count = _state.History.Count;
            int first = count;
            foreach (uint id in newHistory)
            {
                int index = count;
                while (index > 0 && ReadUInt32LittleEndian(history[(index * 8)..]) > id) index--;
                first = Math.Min(first, index);
                var records = history[((index + 1) * 8)..];
                records[..((count - index) * 8)].CopyTo(records[8..]);
                WriteUInt32LittleEndian(records, id);
                WriteUInt32LittleEndian(records[4..], 1);
                count++;
            }
            WriteInt64LittleEndian(history, count);
            ranges.Add((start + offset, 8));
            ranges.Add((start + offset + 8 + first * 8, (count - first) * 8));
        }

        var missing = additions.Where(s => s.Regular && !_state.Refills.ContainsKey(s.HistoryId))
            .OrderBy(s => s.HistoryId).ToArray();
        if (missing.Length == 0) return 0;

        // The refill table has no spare records. Grow it into the unused
        // serializer buffer, moving only the live suffix of this one slot.
        int growth = 8 * missing.Length;
        int from = layout.EquippedIdsOffset;
        entry[from..layout.DataEnd].CopyTo(entry[(from + growth)..]);
        int position = from;
        foreach (var stack in missing)
        {
            WriteUInt32LittleEndian(entry[position..], stack.HistoryId);
            WriteUInt32LittleEndian(entry[(position + 4)..], stack.Item.AutoRefill ? 1u : 0u);
            position += 8;
        }
        WriteInt32LittleEndian(entry[layout.RefillOffset..], _state.Refills.Count + missing.Length);
        ranges.Add((start + layout.RefillOffset, 4));
        return growth;
    }

    private void WriteBag(Span<byte> entry, int start, Bag bag, bool stored, ref uint order,
        List<(int Start, int Length)> ranges, uint[] handles)
    {
        var changes = _rows.Where(r => r.Stack.Stored == stored && r.Stack.Changed);
        var removed = new HashSet<int>();
        var additions = new List<(uint Handle, int Quantity)>();
        foreach (uint handle in handles) additions.Add((handle, 1));
        foreach (var row in changes)
        {
            if (row.Index < 0) additions.Add((GoodsHandle | row.Stack.GoodsId, row.Stack.Quantity));
            else if (row.Stack.Quantity == 0) removed.Add(row.Index);
            else if (row.Stack.IsSpirit)
            {
                int offset = bag.Record(row.Index);
                WriteUInt32LittleEndian(entry[offset..], GoodsHandle | row.Stack.GoodsId);
                ranges.Add((start + offset, 4));
            }
            else
            {
                int offset = bag.Record(row.Index) + 4;
                WriteInt32LittleEndian(entry[offset..], row.Stack.Quantity);
                ranges.Add((start + offset, 4));
            }
        }

        if (additions.Count != removed.Count)
        {
            WriteInt32LittleEndian(entry[bag.Offset..], bag.Used + additions.Count - removed.Count);
            ranges.Add((start + bag.Offset, 4));
        }
        if (additions.Count > 0)
        {
            // Gear positions are already referenced in the equipment draft.
            // Reserve those before reusing any slots released by goods edits.
            var free = bag.Free.Take(handles.Length).Concat(bag.Free.Skip(handles.Length).Concat(removed).Order())
                .Take(additions.Count).ToArray();
            int highWater = ReadInt32LittleEndian(entry[bag.Counters..]);
            for (int i = 0; i < additions.Count; i++)
            {
                int index = free[i];
                removed.Remove(index);
                highWater = Math.Max(highWater, bag.Keys + index);
                int offset = bag.Record(index);
                var stack = additions[i];
                WriteUInt32LittleEndian(entry[offset..], stack.Handle);
                WriteInt32LittleEndian(entry[(offset + 4)..], stack.Quantity);
                WriteUInt32LittleEndian(entry[(offset + 8)..], ++order);
                ranges.Add((start + offset, Stride));
            }
            WriteInt32LittleEndian(entry[bag.Counters..], highWater);
            WriteUInt32LittleEndian(entry[(bag.Counters + 4)..], order);
            ranges.Add((start + bag.Counters, 8));
        }
        foreach (int index in removed)
        {
            int offset = bag.Record(index);
            entry.Slice(offset, Stride).Clear();
            ranges.Add((start + offset, Stride));
        }
    }

    internal void Verify(ReadOnlySpan<byte> entry, CharacterLayout layout, EquipmentDraft gear)
    {
        var handles = gear.HeldAdditions;
        if (Changes == 0 && handles.Length == 0 && !gear.Acquisitions.Any()) return;
        var after = Read(entry, layout);
        var expected = Inventory.Where(s => s.Quantity > 0)
            .Select(s => s with { OriginalQuantity = s.Quantity, OriginalLevel = s.Level });
        if (after._state == null || after.SavedTrophies != Trophies || !expected.SequenceEqual(after.Inventory))
            throw new InvalidDataException("The inventory differs from the reviewed stacks.");
        var history = new HashSet<uint>(_state!.History);
        history.UnionWith(gear.Acquisitions);
        history.UnionWith(Acquisitions());
        for (int i = 0; i < handles.Length; i++)
        {
            int offset = after._state.Held.Record(_state.Held.Free[i]);
            if (ReadUInt32LittleEndian(entry[offset..]) != handles[i] || ReadUInt32LittleEndian(entry[(offset + 4)..]) != 1)
                throw new InvalidDataException("New equipment or a returned Ash is missing from the carried inventory.");
        }
        var refills = new Dictionary<uint, uint>(_state.Refills);
        foreach (var stack in Inventory.Where(s => s.OriginalQuantity == 0))
        {
            if (stack.Regular)
                refills.TryAdd(stack.HistoryId, stack.Item.AutoRefill ? 1u : 0u);
        }
        if (!history.SetEquals(after._state.History) || refills.Count != after._state.Refills.Count ||
            refills.Any(p => !after._state.Refills.TryGetValue(p.Key, out uint value) || value != p.Value))
            throw new InvalidDataException("Item history or chest preferences differ from the reviewed changes.");
    }
}
