using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.V260Inventory.Allocation;

namespace Ersm.Core.Tests;

public class V260InventoryTests
{
    private static V260Start Start(byte id, byte keepsake = 0)
    {
        byte[] face = new byte[288];
        "FACE"u8.CopyTo(face);
        WriteInt32LittleEndian(face.AsSpan(4), 4);
        WriteInt32LittleEndian(face.AsSpan(8), face.Length);
        return V260Start.Build(id, "Test", 1, 0, keepsake, 0, face);
    }

    [Theory]
    [InlineData(0, 0, 12, 4)]
    [InlineData(1, 3, 13, 5)]
    [InlineData(2, 0, 12, 4)]
    [InlineData(3, 0, 13, 5)]
    [InlineData(7, 0, 14, 4)]
    [InlineData(9, 0, 12, 4)]
    [InlineData(10, 0, 12, 4)]
    public void RebuildsReferencesAcrossTheEndOfTheTable(byte id, byte keepsake, int entries, int projectiles)
    {
        var start = Start(id, keepsake);
        var inventory = V260Inventory.Build(start, 5117);
        var data = inventory.PlayerToFace;
        Assert.Equal(entries, ReadInt32LittleEndian(data.AsSpan(0x3A4)));
        Assert.Equal(projectiles, ReadInt32LittleEndian(data.AsSpan(0x94CC)));
        Assert.Equal(0x80810000u, ReadUInt32LittleEndian(data.AsSpan(0x34C + 3 * 4)));

        var items = new Dictionary<uint, uint>();
        var links = new List<uint>();
        using var reader = new BinaryReader(new MemoryStream(inventory.ItemTable));
        for (int i = 0; i < 5120; i++)
        {
            uint handle = reader.ReadUInt32();
            uint item = reader.ReadUInt32();
            if (handle == 0)
            {
                Assert.Equal(uint.MaxValue, item);
                continue;
            }
            items.Add(handle, item);
            if (i < 4) Assert.Equal(12u, handle >> 28);
            else Assert.Equal(0UL, reader.ReadUInt64());
            if (handle >> 28 == 8)
            {
                uint link = reader.ReadUInt32();
                if (link != 0) links.Add(link);
                Assert.Equal(0, reader.ReadByte());
            }
        }
        Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position);
        Assert.Equal(4, links.Distinct().Count());
        Assert.All(links, h => Assert.Equal(8u, items[h] >> 28));
        int index = 2;
        for (int slot = 0; slot < 22; slot++)
        {
            uint expected = ReadUInt32LittleEndian(start.Equipment.AsSpan(slot * 4));
            uint handle = ReadUInt32LittleEndian(data.AsSpan(0x34C + slot * 4));
            int equippedIndex = ReadInt32LittleEndian(data.AsSpan(0x280 + slot * 4));
            if (expected == uint.MaxValue)
            {
                Assert.Equal(0u, handle);
                Assert.Equal(-1, equippedIndex);
                continue;
            }
            Assert.Equal(expected, items[handle] & 0x0FFFFFFF);
            Assert.Equal(index + 384, equippedIndex);
            int offset = 0x3A8 + 12 * index++;
            Assert.Equal(handle, ReadUInt32LittleEndian(data.AsSpan(offset)));
            int amount = expected switch { 50000000 => 20, 50010000 => 10, 50030000 => 30, _ => 1 };
            Assert.Equal(amount, ReadInt32LittleEndian(data.AsSpan(offset + 4)));
        }
        if (keepsake == 3)
            Assert.Equal(0xB000271Au, ReadUInt32LittleEndian(data.AsSpan(0x3A8 + 12 * index++)));
        Assert.Equal(entries, index);
    }

    [Theory]
    [InlineData(9, 100, false)]
    [InlineData(9, 5080, true)]
    [InlineData(0, 4717, false)]
    [InlineData(0, 2299, true)]
    [InlineData(0, 1945, false, 2)]
    public void VerifierRejectsChangesOutsideTheOriginalProfileCheck(byte classId, int firstIndex, bool alternate,
        int cycle = 1)
    {
        var start = Start(classId);
        var allocation = classId == 9 ? (alternate ? AlternateTail : Standard)
            : cycle == 2 ? ThirdCycle : alternate ? NextCycleWithGap : NextCycle;
        var inventory = V260Inventory.Build(start, firstIndex, allocation);
        if (classId == 0)
        {
            uint first = 0x80800000u + ((uint)cycle << 16) + (uint)firstIndex;
            Assert.Equal(first, ReadUInt32LittleEndian(inventory.PlayerToFace.AsSpan(0x34C)));
            uint attachment = (first | 0x40000000u) + (alternate ? 65u : 61u);
            Assert.Equal(attachment, ReadUInt32LittleEndian(inventory.ItemTable));
        }
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inventory.ItemTable.CopyTo(data, 32);
        int player = 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(data, player);
        int face = player + inventory.PlayerToFace.Length;
        start.Profile.AsSpan(58, 288).CopyTo(data.AsSpan(face));
        int storage = face + 288 + 11;
        inventory.Storage.CopyTo(data, storage);

        Assert.Equal(classId, CreationComparison.CheckBlocks(data, start.Profile, StartCheck.Inventory));
        foreach (int offset in new[] { 32, 34, 36, player + 0x280, player + 0x34E, player + 0x350, player + 0x3A4,
                     player + 0x3C4, player + 0x94D0, face - 1, storage, storage + 0x600C })
        {
            data[offset] ^= 1;
            Assert.Equal(classId, CreationComparison.CheckBlocks(data, start.Profile));
            Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, StartCheck.Inventory));
            data[offset] ^= 1;
        }
    }

    [Fact]
    public void SplitLayoutPlacesFourWeaponsInThePreviousCycle()
    {
        var inventory = V260Inventory.Build(Start(0), 59, FourthCycleSplit);
        var table = inventory.ItemTable;
        int offset = table.Length - (5120 - 4835) * 8 - 4 * 21;
        for (int i = 0; i < 4; i++, offset += 21)
        {
            Assert.Equal(0x808212DFu + (uint)i, ReadUInt32LittleEndian(table.AsSpan(offset)));
            Assert.Equal(i < 2 ? 14140003 : 110000, ReadInt32LittleEndian(table.AsSpan(offset + 4)));
        }
    }

    [Theory]
    [InlineData(nameof(NextCycleReordered), 1513, 0xC081067Cu, 235)]
    [InlineData(nameof(ThirdCycleAlternateOrder), 799, 0xC082035Cu, 363)]
    [InlineData(nameof(FourthCycleSplit), 59, 0xC0830082u, 235)]
    [InlineData(nameof(FourthCycle), 2327, 0xC0830954u, 235)]
    public void VerifiesLaterVagabondAllocations(string layout, int index, uint attachment, int order)
    {
        var allocation = Enum.Parse<V260Inventory.Allocation>(layout);
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), index, allocation));
        var start = Start(0);
        var inventory = V260Inventory.Build(start, index, allocation);
        Assert.Equal(attachment, ReadUInt32LittleEndian(inventory.ItemTable));
        Assert.Equal(order, ReadInt32LittleEndian(inventory.PlayerToFace.AsSpan(0x3B0)));
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inventory.ItemTable.CopyTo(data, 32);
        int player = 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(data, player);
        int face = player + inventory.PlayerToFace.Length;
        start.Profile.AsSpan(58, 288).CopyTo(data.AsSpan(face));
        inventory.Storage.CopyTo(data, face + 288 + 11);
        int Check() => CreationComparison.CheckBlocks(data, start.Profile, StartCheck.Inventory);
        Assert.Equal(0, Check());
        foreach (int offset in new[] { 32, 34, 48, player + 0x34E, player + 0x350, player + 0x3B0, player + 0x93AC })
        {
            data[offset] ^= 1;
            Assert.Throws<InvalidDataException>(() => Check());
            data[offset] ^= 1;
        }
    }

    [Fact]
    public void AcceptsTheCompleteAlternateVagabondOrderOnly()
    {
        var start = Start(0);
        var inventory = V260Inventory.Build(start, 1234);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inventory.ItemTable.CopyTo(data, 32);
        int player = 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(data, player);
        int face = player + inventory.PlayerToFace.Length;
        start.Profile.AsSpan(58, 288).CopyTo(data.AsSpan(face));
        inventory.Storage.CopyTo(data, face + 288 + 11);

        int Check() => CreationComparison.CheckBlocks(data, start.Profile, StartCheck.Inventory);
        Assert.Equal(0, Check());
        int[] orders = [363, 365, 367, 369, 371, 373, 374, 376, 379, 381, 383, 385];
        for (int i = 0; i < orders.Length; i++)
            WriteInt32LittleEndian(data.AsSpan(player + 0x3B0 + 12 * i), orders[i]);
        Assert.Throws<InvalidDataException>(() => Check());
        WriteInt32LittleEndian(data.AsSpan(player + 0x93AC), 399);
        WriteInt32LittleEndian(data.AsSpan(player + 0x93B0), 193);
        Assert.Equal(0, Check());
        foreach (int offset in new[] { 0x3B0, 0x3F8, 0x434, 0x93AC, 0x93B0 })
        {
            data[player + offset] ^= 1;
            Assert.Throws<InvalidDataException>(() => Check());
            data[player + offset] ^= 1;
        }
    }

    [Fact]
    public void ActiveItemHistoryIsSortedAndCountsEachItemOnlyOnce()
    {
        var history = V260StartingHistory.Build(Start(1, 3));
        Assert.Equal(22, ReadInt32LittleEndian(history.ActiveItems));
        var ids = new List<uint>();
        for (int i = 8; i < history.ActiveItems.Length; i += 8)
        {
            ids.Add(ReadUInt32LittleEndian(history.ActiveItems.AsSpan(i)));
            Assert.Equal(1, ReadInt32LittleEndian(history.ActiveItems.AsSpan(i + 4)));
        }
        Assert.Equal(22, ids.Count);
        Assert.Equal(ids.Distinct().Order(), ids);
        Assert.Contains(7140000u, ids); // two starting scimitars
        Assert.Contains(0x4000271Au, ids);
        Assert.Equal(16, ReadInt32LittleEndian(V260StartingHistory.Build(Start(9)).ActiveItems));
    }

    [Fact]
    public void VerifiesStartingRegionAndHistoryWithoutUsingInactiveRecords()
    {
        var history = V260StartingHistory.Build(Start(9));
        const int world = 0x108;
        const int items = world + 0x10B1;
        const int tutorials = world + 0x1C639;
        byte[] block = new byte[tutorials + 8];
        history.GesturesAndRegion.CopyTo(block, 0);
        Assert.Equal(-2, ReadInt32LittleEndian(block.AsSpan(0xFC)));
        Assert.Equal(1, ReadInt32LittleEndian(block.AsSpan(0x100)));
        Assert.Equal(1001001, ReadInt32LittleEndian(block.AsSpan(0x104)));
        block[world + 0x28] = 1;
        WriteInt32LittleEndian(block.AsSpan(world + 0x79), 0x1000);
        history.ActiveItems.CopyTo(block, items);
        block[items + history.ActiveItems.Length] = 0xFF;
        WriteInt32LittleEndian(block.AsSpan(tutorials), 0x100AE);
        WriteInt32LittleEndian(block.AsSpan(tutorials + 4), 0x400);
        history.Verify(block);
        Assert.Throws<InvalidDataException>(() => history.Verify(block.AsSpan(0, block.Length - 1)));
        foreach (int index in new[] { 0, 0x100, 0x104, world + 0x28, world + 0x79, items, items + 8, tutorials })
        {
            block[index] ^= 1;
            Assert.Throws<InvalidDataException>(() => history.Verify(block));
            block[index] ^= 1;
        }
    }

    [Fact]
    public void BothHeroOrderVariantsRoundTripWithoutMixingCounters()
    {
        var start = Start(2);
        foreach (var allocation in new[] { Standard, AlternateOrder })
        {
            var source = V260Inventory.Build(start, 3757, allocation);
            var data = source.PlayerToFace;
            Assert.Equal(allocation == Standard ? 235 : 363, ReadInt32LittleEndian(data.AsSpan(0x3B0)));
            Assert.Equal(allocation == Standard ? 403 : 399, ReadInt32LittleEndian(data.AsSpan(0x93AC)));
            var rebuilt = V260Inventory.ForComparison(start, data, source.ItemTable);
            Assert.Equal(data, rebuilt.PlayerToFace);
        }
    }

    [Fact]
    public void LaterKeepsakeAllocationsStillRequireOriginalItemsAndLinks()
    {
        var start = Start(0, 5);
        var capture = V260Inventory.Build(start, 123, NextCycle);
        var table = capture.ItemTable;
        var player = capture.PlayerToFace;
        V260Inventory Inspect() => V260Inventory.ForComparison(start, player, table);
        var rebuilt = Inspect();
        Assert.Equal(table, rebuilt.ItemTable);
        Assert.Equal(player, rebuilt.PlayerToFace);

        player[0x34C]--;
        Assert.Throws<InvalidDataException>(() => Inspect());
        player[0x34C]++;
        // Four attachment records, then 123 empty entries before the first weapon.
        table[4 * 8 + 123 * 8 + 4] ^= 1;
        Assert.Throws<InvalidDataException>(() => Inspect());
    }

    [Fact]
    public void RejectsUnsupportedAllocationsAndKeepsakes()
    {
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), 5120));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), -1));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9, 3), 0));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(1), 0));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(3), 0, AlternateTail));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), 0, NextCycle));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), 0, ThirdCycle));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(0), 0, AlternateTail));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(4), 0, AlternateOrder));
    }
}
