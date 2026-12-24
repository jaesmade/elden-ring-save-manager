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
    private const int InventoryCount = 0x3A4;
    private const int InventoryEntries = 0x3A8;
    private const uint Empty = uint.MaxValue;
    internal enum Allocation { Standard, AlternateOrder, AlternateTail, NextCycle, NextCycleWithGap, ThirdCycle }

    // These are the observed order fields for occupied inventory entries.
    // Keep the Warrior's extra item scoped to its captured keepsake.
    private static uint[] Order(byte classId, byte keepsake) => (classId, keepsake) switch
    {
        (0, 0) => [235, 237, 239, 241, 243, 245, 246, 248, 251, 253, 255, 257],
        (1, 3) => [433, 435, 437, 438, 441, 443, 444, 446, 449, 451, 453, 455, 457],
        (2, 0) => [363, 365, 367, 369, 371, 372, 374, 376, 379, 381, 383, 385],
        (3, 0) => [239, 241, 243, 245, 247, 249, 250, 252, 255, 257, 259, 261, 263],
        (7, 0) => [243, 245, 247, 249, 251, 253, 254, 256, 259, 261, 263, 265, 267, 269],
        (9, 0) => [219, 221, 223, 225, 226, 228, 230, 232, 235, 237, 239, 241],
        (10, 0) => [235, 237, 239, 241, 243, 244, 246, 248, 251, 253, 255, 257],
        _ => throw new InvalidDataException("Unverified starting inventory for this class and keepsake.")
    };

    internal static V260Inventory ForComparison(V260Start start, ReadOnlySpan<byte> playerToFace, ReadOnlySpan<byte> table)
    {
        uint firstHandle = ReadUInt32LittleEndian(playerToFace[EquippedHandles..]);
        int index = (int)(firstHandle & 0xFFFF);
        if (firstHandle >> 16 == 0x8082)
            return Build(start, index, Allocation.ThirdCycle);
        bool nextCycle = firstHandle >> 16 == 0x8081;
        // The first order selects a known layout. All twelve orders and
        // both counters are generated independently of appearance.
        if (!nextCycle && start.Player[0xB7] == 0 && ReadUInt32LittleEndian(playerToFace[(InventoryEntries + 8)..]) == 363)
            return Build(start, index, Allocation.AlternateOrder);

        var inventory = Build(start, index, nextCycle ? Allocation.NextCycle : Allocation.Standard);
        if (table.SequenceEqual(inventory.ItemTable)) return inventory;

        // Only retry the other complete layout observed for this class.
        // The caller still compares every record and all equipment links.
        return (start.Player[0xB7], nextCycle) switch
        {
            (9, false) => Build(start, index, Allocation.AlternateTail),
            (0, true) => Build(start, index, Allocation.NextCycleWithGap),
            _ => inventory
        };
    }

    internal static V260Inventory Build(V260Start start, int firstIndex, Allocation allocation = Allocation.Standard)
    {
        byte classId = start.Player[0xB7];
        var order = Order(classId, start.Player[0xBB]);
        if ((uint)firstIndex >= ItemCount)
            throw new InvalidDataException("Unsupported starting item allocation.");
        int cycle = allocation switch
        {
            Allocation.Standard => 0,
            Allocation.AlternateOrder when classId == 0 => 0,
            Allocation.AlternateTail when classId == 9 => 0,
            Allocation.NextCycle or Allocation.NextCycleWithGap when classId == 0 => 1,
            Allocation.ThirdCycle when classId == 0 => 2,
            _ => throw new InvalidDataException("Unverified item allocation for this class.")
        };
        if (allocation == Allocation.AlternateOrder)
            for (int i = 0; i < order.Length; i++) order[i] += 128;

        uint[] projectiles = classId switch
        {
            1 => [50000000, 50010000, 52000000, 52020000, 0x40000BAE],
            3 => [50000000, 50010000, 50030000, 52000000, 52020000],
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
        var items = new ItemTableBuilder(firstIndex + cycle * ItemCount);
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
        if (classId == 1) AddEntry(0xB000271A, 1);
        if (used != order.Length) throw new InvalidDataException("Unexpected starting item count.");
        Set(InventoryCount, (uint)used);
        for (int i = used; i < 26; i++) Set(InventoryEntries + i * 12 + 8, 1);
        for (int i = 0; i < 3; i++) Set(0x81B4 + i * 12, 1);
        Set(0x93AC, classId is 1 or 2 || allocation == Allocation.AlternateOrder ? 0x18Fu : 0x193u);
        Set(0x93B0, (order[^1] + 1) / 2);

        // Empty spells, quick items, projectile list and the second equipment list.
        for (int offset = 0x93B4; offset <= 0x9474; offset += 8) Set(offset, Empty);
        Set(0x9478, Empty);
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
        var storage = new byte[0x6010];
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

    private sealed class ItemTableBuilder(int firstIndex)
    {
        private readonly Item[] _records = new Item[ItemCount];
        private int _next = firstIndex;

        private uint Handle(uint kind) =>
            kind | 0x00800000u | (uint)(_next / ItemCount << 16) | (uint)(_next % ItemCount);

        internal uint Add(uint id, uint attachmentId = 0)
        {
            uint handle = Handle(id < 0x10000000 ? 0x80000000u : 0x90000000u);
            int index = _next++ % ItemCount;
            uint attachment = 0;
            if (attachmentId != 0)
            {
                attachment = Handle(0xC0000000);
                _records[_next++ % ItemCount] = new(attachment, 0x80000000 | attachmentId, 0);
            }
            _records[index] = new(handle, id, attachment);
            return handle;
        }

        // Shared records beyond the character's own gear. Gaps in the allocation
        // participate in handle numbering. The last groups have two observed orders.
        internal void AddSharedRecords(Allocation allocation)
        {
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
