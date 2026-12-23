using static System.Buffers.Binary.BinaryPrimitives;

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
    [InlineData(100, false)]
    [InlineData(5080, true)]
    public void VerifierRejectsChangesOutsideTheOriginalProfileCheck(int firstIndex, bool alternate)
    {
        var start = Start(9);
        var inventory = V260Inventory.Build(start, firstIndex, alternate);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inventory.ItemTable.CopyTo(data, 32);
        int player = 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(data, player);
        int face = player + inventory.PlayerToFace.Length;
        start.Profile.AsSpan(58, 288).CopyTo(data.AsSpan(face));
        int storage = face + 288 + 11;
        inventory.Storage.CopyTo(data, storage);

        Assert.Equal(9, CreationComparison.CheckBlocks(data, start.Profile, inventory: true));
        foreach (int offset in new[] { 36, player + 0x280, player + 0x350, player + 0x3A4,
                     player + 0x3C4, player + 0x94D0, face - 1, storage, storage + 0x600C })
        {
            data[offset] ^= 1;
            Assert.Equal(9, CreationComparison.CheckBlocks(data, start.Profile));
            Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, inventory: true));
            data[offset] ^= 1;
        }
    }

    [Fact]
    public void RejectsUnsupportedAllocationsAndKeepsakes()
    {
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), 5120));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9), -1));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(9, 3), 0));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(1), 0));
        Assert.Throws<InvalidDataException>(() => V260Inventory.Build(Start(3), 0, true));
    }
}
