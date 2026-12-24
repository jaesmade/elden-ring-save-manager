using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Reconstruct the inventory regions of an observed fresh start. The game chooses
// the first item index independently of class, even for repeated Wretch starts.
internal sealed record V260Inventory(byte[] ItemTable, byte[] PlayerToFace, byte[] Storage)
{
    internal const int ItemCount = 5120;
    private const int EquippedHandles = 0x34C;
    internal const int ProjectileCount = 0x94CC;
    internal const int AfterProjectiles = 0xAC;
    internal const int InventoryCount = 0x3A4;
    internal const int InventoryEntries = 0x3A8;
    internal const int InitialEntries = 26;
    internal const int KeyCount = 0x81A8;
    internal const int KeyEntries = KeyCount + 4;
    internal const int StorageSize = 0x6010;
    private const uint Empty = uint.MaxValue;
    internal enum Allocation
    {
        Standard, AlternateOrder, AlternateTail, NextCycle, NextCycleWithGap, NextCycleReordered,
        ThirdCycle, ThirdCycleAlternateOrder, FourthCycle, FourthCycleSplit
    }

    // These are the observed order fields for occupied inventory entries.
    // The Vagabond's twelve original entries shift together ahead of the gift.
    private static uint[] Order(byte classId, byte keepsake) => (classId, keepsake) switch
    {
        (0, 0) => [235, 237, 239, 241, 243, 245, 246, 248, 251, 253, 255, 257],
        (0, _) => VagabondOrder(V260Keepsake.FromCode(keepsake)),
        (1, 3) => [433, 435, 437, 438, 441, 443, 444, 446, 449, 451, 453, 455, 457],
        (2 or 10, 0) => [235, 237, 239, 241, 243, 244, 246, 248, 251, 253, 255, 257],
        (3, 0) => [239, 241, 243, 245, 247, 249, 250, 252, 255, 257, 259, 261, 263],
        (4 or 6 or 7, 0) => [243, 245, 247, 249, 251, 253, 254, 256, 259, 261, 263, 265, 267, 269],
        (5, 0) => [239, 241, 243, 245, 247, 249, 250, 252, 255, 257, 259, 261, 263, 265],
        (8, 0) => [235, 237, 239, 241, 243, 245, 246, 248, 251, 253, 255, 257, 259],
        (9, 0) => [219, 221, 223, 225, 226, 228, 230, 232, 235, 237, 239, 241],
        (11, 0) => [235, 237, 239, 241, 242, 244, 246, 248, 251, 253, 255, 257],
        _ => throw new InvalidDataException("Unverified starting inventory for this class and keepsake.")
    };

    private static uint[] VagabondOrder(V260Keepsake gift)
    {
        var order = Order(0, 0);
        uint shift = gift.Order - 2 - order[^1];
        for (int i = 0; i < order.Length; i++) order[i] += shift;
        return gift.Slot == V260Keepsake.Placement.KeyItem ? order : [.. order, gift.Order];
    }

    internal static V260Inventory ForComparison(V260Start start, ReadOnlySpan<byte> playerToFace, ReadOnlySpan<byte> table)
    {
        uint firstHandle = ReadUInt32LittleEndian(playerToFace[EquippedHandles..]);
        int index = (int)(firstHandle & 0xFFFF);
        bool captured = (start.Player[0xB7], start.Player[0xBB], firstHandle >> 16) is
            (0, > 0, >= 0x8081 and <= 0x8087) or (4 or 5 or 8, 0, 0x8081)
            or (6 or 10, 0, 0x8082) or (11, 0, 0x8083);
        if (captured)
            return Build(start, index, Allocation.Standard, new CapturedPositions(table, playerToFace));
        bool alternate = ReadUInt32LittleEndian(playerToFace[(InventoryEntries + 8)..]) == 363;
        ReadOnlySpan<Allocation> layouts = (start.Player[0xB7], firstHandle >> 16) switch
        {
            (9, 0x8080) => [Allocation.Standard, Allocation.AlternateTail],
            (0 or 2, 0x8080) when alternate => [Allocation.AlternateOrder],
            (_, 0x8080) => [Allocation.Standard],
            (0, 0x8081) => [Allocation.NextCycle, Allocation.NextCycleWithGap, Allocation.NextCycleReordered],
            (0, 0x8082) => [alternate ? Allocation.ThirdCycleAlternateOrder : Allocation.ThirdCycle],
            (0, 0x8083) => [Allocation.FourthCycle, Allocation.FourthCycleSplit],
            _ => throw new InvalidDataException("Unverified starting inventory cycle.")
        };
        // Compare complete candidate tables. The caller checks all links, orders
        // and counters and reports the first differing byte for the last candidate.
        for (int i = 0; i < layouts.Length - 1; i++)
        {
            var inventory = Build(start, index, layouts[i]);
            if (table.SequenceEqual(inventory.ItemTable)) return inventory;
        }
        return Build(start, index, layouts[^1]);
    }

    internal static V260Inventory Build(V260Start start, int firstIndex, Allocation allocation = Allocation.Standard)
        => Build(start, firstIndex, allocation, null);

    private static V260Inventory Build(V260Start start, int firstIndex, Allocation allocation, CapturedPositions? positions)
    {
        byte classId = start.Player[0xB7];
        var order = Order(classId, start.Player[0xBB]);
        if ((uint)firstIndex >= ItemCount)
            throw new InvalidDataException("Unsupported starting item allocation.");
        int cycle = allocation switch
        {
            Allocation.Standard => 0,
            Allocation.AlternateOrder when classId is 0 or 2 => 0,
            Allocation.AlternateTail when classId == 9 => 0,
            Allocation.NextCycle or Allocation.NextCycleWithGap or Allocation.NextCycleReordered when classId == 0 => 1,
            Allocation.ThirdCycle or Allocation.ThirdCycleAlternateOrder when classId == 0 => 2,
            Allocation.FourthCycle or Allocation.FourthCycleSplit when classId == 0 => 3,
            _ => throw new InvalidDataException("Unverified item allocation for this class.")
        };
        if (allocation is Allocation.AlternateOrder or Allocation.ThirdCycleAlternateOrder)
            for (int i = 0; i < order.Length; i++) order[i] += 128;

        var gift = start.Keepsake;
        uint[] projectiles = start.Player[0xBB] switch
        {
            2 or 6 or 8 => [50000000, 50010000, 52000000, 52020000, 0x4000033E, 0x40000BAE, 0x40000D16],
            3 or 4 or 5 => [50000000, 50010000, 52000000, 52020000, 0x40000BAE],
            7 => [50000000, 50010000, 52000000, 52020000, 0x40000BAE, 0x40000D16],
            _ when classId == 3 => [50000000, 50010000, 50030000, 52000000, 52020000],
            _ => [50000000, 50010000, 52000000, 52020000]
        };
        int equipped = ProjectileCount + 4 + 8 * projectiles.Length;
        var data = new byte[equipped + AfterProjectiles];
        start.Player.CopyTo(data, 0);
        for (int offset = V260Start.PlayerSize; offset < 0x280; offset += 16)
            Set(offset, Empty); // inactive effects
        data.AsSpan(0x280, V260Start.EquipmentSize).Fill(0xFF);
        Set(0x2D8, 1);
        start.Equipment.CopyTo(data, 0x2F4);
        data.AsSpan(equipped).Fill(0xFF);

        int used = 0;
        AddEntry(0xB0000073, 1);
        AddEntry(0xB00000A6, 1);
        var items = new ItemTableBuilder(firstIndex + cycle * ItemCount, positions);
        for (int slot = 0; slot < 16; slot++)
        {
            uint id = ReadUInt32LittleEndian(start.Equipment.AsSpan(slot * 4));
            if (id == Empty) continue;
            uint tagged = slot < 12 ? id : id | 0x10000000;
            uint handle = items.Add(tagged);
            Set(0x280 + slot * 4, 0x180u + (uint)used);
            Set(EquippedHandles + slot * 4, handle);
            Set(equipped + slot * 4, tagged);
            AddEntry(handle, id switch { 50000000 => 20, 50010000 => 10, 50030000 => 30, _ => 1 });
        }
        foreach (uint spell in start.Spells) AddEntry(0xB0000000 | spell, 1);
        bool keyItem = gift.Slot == V260Keepsake.Placement.KeyItem;
        uint giftIndex = 0x180u + (uint)used;
        if (gift.Quantity > 0 && !keyItem) AddEntry(gift.Handle, gift.Quantity);
        if (used != order.Length) throw new InvalidDataException("Unexpected starting item count.");
        Set(InventoryCount, (uint)used);
        for (int i = used; i < InitialEntries; i++)
            if (!keyItem || i != 16) Set(InventoryEntries + i * 12 + 8, 1);
        for (int i = 0; i < 3; i++) Set(0x81B4 + i * 12, 1);
        if (keyItem)
        {
            Set(KeyCount, 1);
            Set(KeyEntries, gift.Handle);
            Set(KeyEntries + 4, gift.Quantity);
            Set(KeyEntries + 8, gift.Order);
        }
        if (start.Player[0xBB] == 2) Set(KeyEntries + 8, 0);
        Set(0x93AC, keyItem ? 0x18Eu : gift.Quantity > 0 || allocation is Allocation.AlternateOrder or Allocation.ThirdCycleAlternateOrder
            ? 0x18Fu : 0x193u);
        Set(0x93B0, ((keyItem ? gift.Order : order[^1]) + 1) / 2);

        // Spells have untagged IDs with an unused link word. The selector
        // after the fourteen slots is zero when the first spell is active.
        for (int offset = 0x93B4; offset <= 0x9474; offset += 8) Set(offset, Empty);
        for (int i = 0; i < start.Spells.Length; i++)
        {
            Set(0x93B4 + i * 8, start.Spells[i]);
            Set(0x93B8 + i * 8, Empty);
        }
        if (!start.Spells.IsEmpty) Set(0x9424, 0);
        Set(0x9478, Empty);
        if (gift.Slot == V260Keepsake.Placement.Talisman)
        {
            Set(0x280 + 17 * 4, giftIndex);
            Set(EquippedHandles + 17 * 4, gift.Handle);
            Set(equipped + 17 * 4, gift.HistoryId);
        }
        if (gift.Slot == V260Keepsake.Placement.QuickItem)
        {
            Set(0x9428, gift.Handle);
            Set(0x942C, giftIndex);
            Set(0x9478, 0);
            Set(equipped + 0x58, gift.HistoryId);
        }
        Set(0x947C, 0xB0000073);
        Set(0x9480, 0x180);
        for (int offset = 0x9488; offset <= 0x94B0; offset += 8) Set(offset, Empty);
        V260Start.Put(data, 0x94B8, [14, 40, 140, 100, 184]);
        Set(ProjectileCount, (uint)projectiles.Length);
        for (int i = 0; i < projectiles.Length; i++)
        {
            Set(ProjectileCount + 4 + i * 8, projectiles[i]);
            Set(ProjectileCount + 8 + i * 8, projectiles[i] == 0x40000BAE ? 0u : 1u);
        }
        Set(equipped + 0x80, 0x40000073);
        items.AddSharedRecords(allocation);
        var storage = new byte[StorageSize];
        WriteUInt32LittleEndian(storage.AsSpan(0x600C), 1);
        return new(items.Serialize(), data, storage);

        void Set(int offset, uint value) => WriteUInt32LittleEndian(data.AsSpan(offset), value);

        void AddEntry(uint handle, uint quantity)
        {
            if (used >= order.Length) throw new InvalidDataException("Too many starting items.");
            int offset = InventoryEntries + used * 12;
            Set(offset, handle);
            Set(offset + 4, quantity);
            Set(offset + 8, order[used++]);
        }
    }

    private readonly record struct Item(uint Handle, uint Id, uint Attachment);

    // Later captures split equipment and shared records across
    // allocation cycles. Recover positions only. The builder regenerates the
    // IDs, counts, attachment links and empty records for full comparison.
    private sealed class CapturedPositions
    {
        private readonly Queue<(uint Id, int Position)> _gear = new();
        private readonly Dictionary<uint, Queue<int>> _shared = new();
        private readonly Dictionary<int, int> _attachments = new();

        internal CapturedPositions(ReadOnlySpan<byte> table, ReadOnlySpan<byte> player)
        {
            var records = new Dictionary<uint, uint>();
            var used = new HashSet<int>();
            while (!table.IsEmpty)
            {
                uint handle = ReadUInt32LittleEndian(table);
                int size = (handle >> 28) switch { 8 => 21, 9 => 16, _ => 8 };
                if (handle != 0)
                {
                    int position = Position(handle);
                    if (!used.Add(position % ItemCount))
                        throw new InvalidDataException("Duplicate starting item index.");
                    records.Add(handle, ReadUInt32LittleEndian(table[4..]));
                    uint link = size == 21 ? ReadUInt32LittleEndian(table[16..]) : 0;
                    if (link != 0) _attachments.Add(position, Position(link));
                }
                table = table[size..];
            }
            for (int slot = 0; slot < 16; slot++)
            {
                uint handle = ReadUInt32LittleEndian(player[(EquippedHandles + slot * 4)..]);
                if (handle == 0) continue;
                if (!records.Remove(handle, out uint id))
                    throw new InvalidDataException("Starting gear references a missing item.");
                _gear.Enqueue((id, Position(handle)));
            }
            foreach (var (handle, id) in records)
            {
                if (handle >> 28 == 12) continue;
                if (!_shared.TryGetValue(id, out var queue)) _shared.Add(id, queue = new());
                queue.Enqueue(Position(handle));
            }
        }

        private static int Position(uint handle)
        {
            int index = (int)(handle & 0xFFFF);
            int cycle = (int)(handle >> 16 & 0xFF) - 0x80;
            if (index >= ItemCount || cycle is < 0 or > 7)
                throw new InvalidDataException("Unexpected starting item position.");
            return cycle * ItemCount + index;
        }

        internal int Take(uint id)
        {
            if (_gear.TryDequeue(out var gear))
            {
                if (gear.Id == id) return gear.Position;
            }
            else if (_shared.TryGetValue(id, out var queue) && queue.TryDequeue(out int position))
                return position;
            throw new InvalidDataException("Unexpected starting item or equipment order.");
        }

        internal int Attachment(int position) => _attachments.TryGetValue(position, out int link)
            ? link : throw new InvalidDataException("Missing weapon attachment.");
    }

    private sealed class ItemTableBuilder(int firstIndex, CapturedPositions? positions)
    {
        private readonly Item[] _records = new Item[ItemCount];
        private int _next;

        private int _shared;
        private Allocation _layout;

        // Positions relative to the first equipped handle, in AddSharedRecords
        // order (including attachments). Only the irregular prefix is listed.
        // Four weapons in the split layout belong to the preceding cycle.
        private int TakePosition()
        {
            int position = firstIndex + _next++;
            if (_layout == Allocation.NextCycleReordered)
            {
                ReadOnlySpan<int> offsets = [97, 98, 99, 104, 105, 106, 107, 100, 101, 102];
                return _shared < offsets.Length ? firstIndex + offsets[_shared++] : position + 86;
            }
            if (_layout == Allocation.FourthCycleSplit)
            {
                ReadOnlySpan<int> offsets = [
                    15, 16, 17, 18, 19, 20, 21, 22, 23, 25,
                    24, 31, 32, 33, 34, 35, 36, 37, 39, 40,
                    38, 46, 47, 48, 49, 50, 51, 53, 54, 55,
                    70, 71, 72, 73, 74, 75, 77, 78, 79, 80, 81, 82,
                    87, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116,
                    122, 123, -348, -347, -346, -345, 128, 129, 130, 131
                ];
                return _shared < offsets.Length ? firstIndex + offsets[_shared++] : position + 28;
            }
            return position;
        }

        private static uint Handle(uint kind, int position) =>
            kind | 0x00800000u | (uint)(position / ItemCount << 16) | (uint)(position % ItemCount);

        internal uint Add(uint id, uint attachmentId = 0)
        {
            int position = positions?.Take(id) ?? TakePosition();
            uint handle = Handle(id < 0x10000000 ? 0x80000000u : 0x90000000u, position);
            int index = position % ItemCount;
            uint attachment = 0;
            if (attachmentId != 0)
            {
                int link = positions?.Attachment(position) ?? TakePosition();
                attachment = Handle(0xC0000000, link);
                _records[link % ItemCount] = new(attachment, 0x80000000 | attachmentId, 0);
            }
            _records[index] = new(handle, id, attachment);
            return handle;
        }

        // Shared records beyond the character's own gear. Gaps in the allocation
        // participate in handle numbering. The last groups have two observed orders.
        internal void AddSharedRecords(Allocation allocation)
        {
            _layout = allocation;
            const uint bare = 110000, weapon = 14140003;
            _next += 5;
            Weapons(bare, bare, bare);
            // One Vagabond skipped four indices here. All later records,
            // including the four attachment handles, move together.
            if (allocation == Allocation.NextCycleWithGap) _next += 4;
            Weapons(bare, bare, bare);
            Armor(902000, 904100, 10200, 902300);
            for (int i = 0; i < 2; i++)
            {
                _next += 5;
                Weapons(bare, bare, bare, bare, bare, bare);
                Armor(130000, 130100, 130200, 130300);
            }
            _next += 5;
            Add(33960010, 30900);
            Add(5030010, 20000);
            Weapons(bare, bare, bare, bare);
            Armor(130000, 130100, 130200, 130300);
            _next += 5;
            Weapons(bare, bare);
            Add(34940000, 30900);
            Add(1150010, 60400);
            Weapons(bare, bare);
            Armor(10000, 961100, 10200, 960300);
            _next += 5;
            Weapons(bare, bare, weapon, weapon, bare, bare);
            Armor(730000, 730100, 730200, 730300);
            if (allocation == Allocation.AlternateTail)
            {
                _next++;
                Add(weapon);
                _next += 4;
                Weapons(bare, bare, weapon, bare, bare);
                Armor(730000, 730100, 730200, 730300);
                Add(bare);
                _next += 5;
                Weapons(weapon, weapon, bare, bare, bare);
            }
            else
            {
                _next += 5;
                Weapons(bare, bare, weapon, weapon, bare, bare);
                Armor(730000, 730100, 730200, 730300);
                _next += 5;
                Weapons(weapon, weapon, bare, bare, bare, bare);
            }
            Armor(730000, 730100, 730200, 730300, 10200, 10300);

            void Weapons(params ReadOnlySpan<uint> ids)
            {
                foreach (uint id in ids) Add(id);
            }

            void Armor(params ReadOnlySpan<uint> ids)
            {
                foreach (uint id in ids) Add(0x10000000 | id);
            }
        }

        internal byte[] Serialize()
        {
            // Attachment records lead the table. Other records, including empty
            // slots, retain their relative order by index after wraparound.
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            foreach (var item in _records.Where(r => r.Handle >> 28 == 12)
                         .Concat(_records.Where(r => r.Handle >> 28 != 12)))
            {
                writer.Write(item.Handle);
                writer.Write(item.Handle == 0 ? Empty : item.Id);
                if (item.Handle >> 28 is 8 or 9) writer.Write(0UL);
                if (item.Handle >> 28 == 8)
                {
                    writer.Write(item.Attachment);
                    writer.Write((byte)0);
                }
            }
            return stream.ToArray();
        }
    }
}
