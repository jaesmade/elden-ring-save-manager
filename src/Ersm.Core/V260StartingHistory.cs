using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Only fields shared by the observed v260 starts. Menu settings, inactive
// history records and event flags are deliberately outside this initializer.
internal sealed record V260StartingHistory(byte[] GesturesAndRegion, byte[] ActiveItems, byte Gift, byte ClassId)
{
    private const int GestureSlots = 64;
    internal const int GesturesAndRegionSize = GestureSlots * 4 + 8;
    internal const int HistorySize = 0x1B588;

    internal static V260StartingHistory Build(V260Start start)
    {
        var gestures = new byte[GesturesAndRegionSize];
        ReadOnlySpan<int> known =
        [
            1, 2, 4, 6, 8, 10, 13, 15, 16, 18, 20, 41, 43, 45, 47, 49, 50, 60, 80, 82,
            101, 102, 104, 106, 108, 110, 120, 141, 142, 144, 146, 161, 180, 182, 185,
            186, 188, 190, 192, 194, 196, 200, 202, 204, 206, 208, 210, 212, 217, 218,
            220, 222, 224, 227, 228, 230, 232
        ];
        V260Start.Put(gestures, 0, known);
        for (int slot = known.Length; slot < GestureSlots; slot++)
            WriteInt32LittleEndian(gestures.AsSpan(slot * 4), -2);
        V260Start.Put(gestures, GestureSlots * 4, [1, 1001001]);

        // Each previously obtained item occurs once, including unequipped
        // starting armor and duplicate weapons. Quantities live in inventory.
        var ids = new SortedSet<uint>
        {
            0x10000000 | 10000, 0x10000000 | 10100, 0x10000000 | 10200, 0x10000000 | 10300,
            0x40000073, 0x400000A6, 0x4000232E, 0x40002334, 0x40002335, 0x40002336,
            0x40002337, 0x40002347, 0x40002359, 0x401EA7A8
        };
        for (int slot = 0; slot < 16; slot++)
        {
            uint id = ReadUInt32LittleEndian(start.Equipment.AsSpan(slot * 4));
            if (id != uint.MaxValue) ids.Add(slot < 12 ? id : id | 0x10000000);
        }
        foreach (uint spell in start.Spells) ids.Add(0x40000000 | spell);
        if (start.Keepsake is { Quantity: > 0 } gift) ids.Add(gift.HistoryId);

        var active = new byte[8 + ids.Count * 8];
        WriteInt32LittleEndian(active, ids.Count);
        int offset = 8;
        foreach (uint id in ids)
        {
            WriteUInt32LittleEndian(active.AsSpan(offset), id);
            WriteInt32LittleEndian(active.AsSpan(offset + 4), 1);
            offset += 8;
        }
        return new(gestures, active, start.Player[0xBB], start.Player[0xB7]);
    }

    internal void Verify(ReadOnlySpan<byte> afterStorage, bool checkWorld = false, ulong? creationOwner = null)
    {
        // Limit the walk to the captured start layout. Check the region list
        // before using its end as the base for the menu and history offsets.
        if (!afterStorage.StartsWith(GesturesAndRegion))
            throw new InvalidDataException("Starting gestures or region differ.");
        var world = afterStorage[GesturesAndRegion.Length..];
        const int menuLength = 0x79;
        const int historyOffset = V260StartingMenu.Size;
        const int tutorials = historyOffset + HistorySize;
        if (world.Length < tutorials + 8 || world[0x28] != 1
            || ReadUInt32LittleEndian(world[0x75..]) != 0
            || ReadUInt32LittleEndian(world[menuLength..]) != 0x1000
            || ReadUInt32LittleEndian(world[tutorials..]) != 0x100AE
            || ReadUInt32LittleEndian(world[(tutorials + 4)..]) != 0x400)
            throw new InvalidDataException("Unknown v260 starting history layout.");
        if (!world[historyOffset..].StartsWith(ActiveItems))
            throw new InvalidDataException("Active item history differs from starting defaults.");
        if (checkWorld)
            V260StartingWorld.Verify(world[tutorials..], Gift, ClassId);
        if (creationOwner is ulong owner)
        {
            // Check the native version tuple and owner at their structural offset.
            var tail = world[(tutorials + V260StartingWorld.Size)..];
            if (tail.Length < 24 || ReadUInt32LittleEndian(tail) != 260
                || ReadUInt32LittleEndian(tail[4..]) != 260 || ReadUInt64LittleEndian(tail[8..]) != 1
                || ReadUInt64LittleEndian(tail[16..]) != owner)
                throw new InvalidDataException("The starting slot history or owner does not match this save.");
        }
    }
}
