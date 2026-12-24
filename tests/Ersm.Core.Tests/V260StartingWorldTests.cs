using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public class V260StartingWorldTests
{
    private static readonly V260StartingWorld.Parameters Start =
        new(28, new(9806, true, true), -33.405f, 39.083f, -179.2f, -2.07694f, 5000, 23, 48, 0);
    private const int Events = 0x425;
    private const int Blocks = Events + 0x1BF9A0;
    private const int Spawn = Blocks + 236;
    private const int Network = Spawn + 80;
    private const int Weather = Network + 131072;

    [Fact]
    public void PotFlagsAreRequiredOnlyForThePotStart()
    {
        var data = V260StartingWorld.Build(Start, 5);
        V260StartingWorld.Verify(data, 5);
        Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data, 6));
        foreach (int bit in new[] { 1460, 9560, 9561, 16150, 16170, 16180 })
        {
            byte mask = (byte)(128 >> (bit % 8));
            Assert.NotEqual(0, data[Events + bit / 8] & mask);
            data[Events + bit / 8] ^= mask;
            Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data, 5));
            data[Events + bit / 8] ^= mask;
        }
    }

    [Theory]
    [InlineData(9800, true, false)]
    [InlineData(9800, true, true)]
    [InlineData(9801, true, false)]
    [InlineData(9802, false, false)]
    [InlineData(9802, true, true)]
    [InlineData(9803, false, false)]
    [InlineData(9803, true, false)]
    [InlineData(9803, true, true)]
    [InlineData(9804, false, false)]
    [InlineData(9804, true, false)]
    [InlineData(9804, true, true)]
    [InlineData(9805, true, false)]
    [InlineData(9805, true, true)]
    [InlineData(9806, true, false)]
    [InlineData(9806, true, true)]
    [InlineData(9807, true, false)]
    [InlineData(9808, true, false)]
    [InlineData(9808, true, true)]
    public void BuildsOnlyOneOfTheObservedEventVariants(int bit, bool flag950, bool paired)
    {
        var variant = new V260StartingEvents.Variant(bit, flag950, paired);
        var world = V260StartingWorld.Build(Start with { Events = variant });
        var events = world.AsSpan(Events, 0x1BF9A0);
        Assert.Equal(327 + (flag950 ? 1 : 0) + (paired ? 2 : 0), CountBits(events));
        Assert.Equal((byte)0x20, events[6]);
        Assert.Equal(0, events[^1]);
        Assert.True((events[bit / 8] & (128 >> (bit % 8))) != 0);
        Assert.Equal(flag950 ? 2 : 0, events[0x76]);
        Assert.Equal(paired ? 128 : 0, events[0x152097]);
        Assert.Equal(paired ? 128 : 0, events[0x152435]);
        Assert.Equal(variant, V260StartingEvents.ReadVariant(events));
        V260StartingWorld.Verify(world);

        static int CountBits(ReadOnlySpan<byte> bytes)
        {
            int count = 0;
            foreach (byte value in bytes) count += int.PopCount(value);
            return count;
        }
    }

    [Theory]
    [InlineData(9800, true, false)]
    [InlineData(9801, true, false)]
    [InlineData(9802, false, false)]
    [InlineData(9803, true, true)]
    [InlineData(9804, true, true)]
    [InlineData(9806, true, true)]
    [InlineData(9807, true, false)]
    [InlineData(9808, true, false)]
    public void RejectsIncompletePairsAndUnobservedFlagCombinations(int choice, bool flag950, bool paired)
    {
        var data = V260StartingWorld.Build(Start with { Events = new(choice, flag950, paired) });
        int first = Events + 0x152097;
        int second = Events + 0x152435;
        foreach (int index in new[] { first, second })
        {
            data[index] ^= 0x80;
            Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
            data[index] ^= 0x80;
        }
        data[Events + 0x76] ^= 2;
        Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
        data[Events + 0x76] ^= 2;
        data[first] ^= 0x80;
        data[second] ^= 0x80;
        if (choice is 9800 or 9803 or 9804 or 9806 or 9808) V260StartingWorld.Verify(data);
        else Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
    }

    [Fact]
    public void BuildsAreaChainAndChecksEveryRegion()
    {
        var data = V260StartingWorld.Build(Start);
        Assert.Equal(Weather + 24, data.Length);
        int cursor = Blocks;
        foreach (int size in new[] { 4, 96, 56, 56, 4 })
        {
            Assert.Equal(size, ReadInt32LittleEndian(data.AsSpan(cursor)));
            cursor += size + 4;
        }
        Assert.Equal(Spawn, cursor);
        Assert.Equal(0x0A010000, ReadInt32LittleEndian(data.AsSpan(Spawn + 12)));
        Assert.Equal(23, ReadInt32LittleEndian(data.AsSpan(Weather + 12)));
        V260StartingWorld.Verify(data);
        Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data.AsSpan(0, data.Length - 1)));
        foreach (int index in new[] { 0, 8, 0x414, Events + 6, Events + 0x4C9, Blocks - 1, Blocks,
                     Blocks + 12, Blocks + 0x70, Blocks + 0xAC, Spawn + 12, Spawn + 76, Weather, Weather + 8 })
        {
            data[index] ^= 2;
            Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
            data[index] ^= 2;
        }
        data[Events + 0x4CA] = 0x80; // second choice
        Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
        data[Events + 0x4CA] = 0;
        WriteSingleLittleEndian(data.AsSpan(Spawn), float.NaN);
        Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
    }

    [Fact]
    public void CreatesEmptyOfflineListsAndSevenUnlitGraces()
    {
        var data = V260StartingWorld.Build(Start);
        var network = data.AsSpan(Network, 131072);
        int cursor = 0;
        foreach (int header in new[] { 2, 5, 0x20006, 8, 9, 0x10007 })
        {
            Assert.Equal(header, ReadInt32LittleEndian(network[cursor..]));
            int length = ReadInt32LittleEndian(network[(cursor + 4)..]);
            Assert.Equal(header == 8 ? 160 : 8, length);
            cursor += 8 + length;
            Assert.Equal(0xFFFF, ReadInt64LittleEndian(network[(cursor - 8)..]));
        }
        Assert.Equal(0xFFFF, ReadInt64LittleEndian(network[cursor..]));
        Assert.False(network[(cursor + 8)..].ContainsAnyExcept((byte)0));
        for (int i = 0; i < 7; i++)
        {
            int offset = 0x44 + i * 20;
            Assert.Equal(0, ReadInt32LittleEndian(network[offset..]));
            Assert.Equal(12, ReadInt32LittleEndian(network[(offset + 4)..]));
            Assert.Equal(10001958 - i, ReadInt32LittleEndian(network[(offset + 8)..]));
            Assert.Equal(0xFF00000000000000UL, ReadUInt64LittleEndian(network[(offset + 12)..]));
        }

        // The game can serialize the same set in a different order.
        WriteInt32LittleEndian(network[0x4C..], 10001952);
        WriteInt32LittleEndian(network[0xC4..], 10001958);
        V260StartingWorld.Verify(data);
        foreach (int offset in new[] { 0, 0x24, 0x28, 0x40, 0x44, 0x48, 0x4C, 0x50, 0x56, 0xD0, 0xF8, 131071 })
        {
            network[offset] ^= 1;
            Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
            network[offset] ^= 1;
        }
        WriteInt32LittleEndian(network[0x4C..], int.MinValue);
        Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
    }

    [Fact]
    public void RejectsUnobservedOrInvalidInputs()
    {
        foreach (var invalid in new[]
        {
            Start with { Lot = -1 }, Start with { Lot = 100 }, Start with { Events = new(9807, true, true) },
            Start with { Events = new(9802, true, false) }, Start with { Events = new(9805, false, true) },
            Start with { X = float.PositiveInfinity }, Start with { Y = float.NaN }, Start with { Z = 0 },
            Start with { Heading = float.NaN }, Start with { WeatherTimer = 100001 },
            Start with { Hour = 24 }, Start with { Minute = 60 }, Start with { Second = -1 }
        })
            Assert.Throws<InvalidDataException>(() => V260StartingWorld.Build(invalid));
    }

    [Fact]
    public void ChecksGeneratedFaceAndWorldTogetherAndKeepsHistoryModeIndependent()
    {
        var face = V260Appearance.Build(1, 0);
        var start = V260Start.Build(9, "Synthetic", 1, 0, 0, 0, face.ProfileFace);
        var inventory = V260Inventory.Build(start, 4200);
        var history = V260StartingHistory.Build(start);
        var world = V260StartingWorld.Build(Start);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        WriteInt32LittleEndian(data.AsSpan(4), 0x0A010000);
        inventory.ItemTable.CopyTo(data, 32);
        int player = 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(data, player);
        int marker = player + inventory.PlayerToFace.Length - 4;
        face.SlotData.CopyTo(data, marker);
        int storage = marker + 303;
        inventory.Storage.CopyTo(data, storage);
        history.GesturesAndRegion.CopyTo(data, storage + 0x6010);
        int regionEnd = storage + 0x6118;
        data[regionEnd + 0x28] = 1;
        WriteInt32LittleEndian(data.AsSpan(regionEnd + 0x79), 0x1000);
        history.ActiveItems.CopyTo(data, regionEnd + 0x10B1);
        int tutorials = regionEnd + 0x1C639;
        world.CopyTo(data, tutorials);
        Assert.Equal(9, CreationComparison.CheckBlocks(data, start.Profile, StartCheck.World, 0));
        foreach (int offset in new[] { 4, tutorials + Events + 500, tutorials + Network + 0x56, tutorials + Weather + 12 })
        {
            data[offset] ^= 1;
            Assert.Equal(9, CreationComparison.CheckBlocks(data, start.Profile, StartCheck.History));
            Assert.Throws<InvalidDataException>(() =>
                CreationComparison.CheckBlocks(data, start.Profile, StartCheck.World, 0));
            data[offset] ^= 1;
        }
    }
}
