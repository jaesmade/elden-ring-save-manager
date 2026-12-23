using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public class V260StartingWorldTests
{
    private static readonly V260StartingWorld.Parameters Start =
        new(28, 9806, -33.405f, 39.083f, -179.2f, -2.07694f, 5000, 23, 48, 0);
    private const int Events = 0x425;
    private const int Blocks = Events + 0x1BF9A0;
    private const int Spawn = Blocks + 236;
    private const int Weather = Spawn + 80 + 131072;

    [Theory]
    [InlineData(9800)]
    [InlineData(9801)]
    [InlineData(9802)]
    [InlineData(9803)]
    [InlineData(9804)]
    [InlineData(9805)]
    [InlineData(9806)]
    [InlineData(9808)]
    public void BuildsOnlyOneOfTheObservedEventVariants(int bit)
    {
        var world = V260StartingWorld.Build(Start with { EventBit = bit });
        var events = world.BeforeNetwork.AsSpan(Events, 0x1BF9A0);
        Assert.Equal(bit is 9800 or 9801 ? 328 : 330, CountBits(events));
        Assert.Equal((byte)0x20, events[6]);
        Assert.Equal(0, events[^1]);
        Assert.True((events[bit / 8] & (128 >> (bit % 8))) != 0);
        Assert.Equal(bit, V260StartingEvents.ReadChoice(events));

        static int CountBits(ReadOnlySpan<byte> bytes)
        {
            int count = 0;
            foreach (byte value in bytes) count += int.PopCount(value);
            return count;
        }
    }

    [Theory]
    [InlineData(9800)]
    [InlineData(9801)]
    [InlineData(9806)]
    public void RequiresTheObservedPairOfWorldFlags(int choice)
    {
        var world = V260StartingWorld.Build(Start with { EventBit = choice });
        var data = new byte[Weather + 24];
        world.BeforeNetwork.CopyTo(data, 0);
        world.Environment.CopyTo(data, Weather);
        int first = Events + 0x152097;
        int second = Events + 0x152435;
        byte expected = choice == 9806 ? (byte)0x80 : (byte)0;
        Assert.Equal(expected, data[first]);
        Assert.Equal(expected, data[second]);
        V260StartingWorld.Verify(data);
        foreach (int index in new[] { first, second, first })
        {
            data[index] ^= 0x80;
            Assert.Throws<InvalidDataException>(() => V260StartingWorld.Verify(data));
        }
    }

    [Fact]
    public void BuildsAreaChainAndChecksEveryRegionExceptNetwork()
    {
        var world = V260StartingWorld.Build(Start);
        var data = new byte[Weather + 24];
        world.BeforeNetwork.CopyTo(data, 0);
        world.Environment.CopyTo(data, Weather);
        int cursor = Blocks;
        foreach (int size in new[] { 4, 96, 56, 56, 4 })
        {
            Assert.Equal(size, ReadInt32LittleEndian(data.AsSpan(cursor)));
            cursor += size + 4;
        }
        Assert.Equal(Spawn, cursor);
        Assert.Equal(0x0A010000, ReadInt32LittleEndian(data.AsSpan(Spawn + 12)));
        Assert.Equal(23, ReadInt32LittleEndian(data.AsSpan(Weather + 12)));
        data.AsSpan(Spawn + 80, 131072).Fill(0x5A);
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
    public void RejectsUnobservedOrInvalidInputs()
    {
        foreach (var invalid in new[]
        {
            Start with { Lot = -1 }, Start with { Lot = 100 }, Start with { EventBit = 9807 },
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
        world.BeforeNetwork.CopyTo(data, tutorials);
        world.Environment.CopyTo(data, tutorials + Weather);
        Assert.Equal(9, CreationComparison.CheckBlocks(data, start.Profile, StartCheck.World, 0));
        foreach (int offset in new[] { 4, tutorials + Events + 500, tutorials + Weather + 12 })
        {
            data[offset] ^= 1;
            Assert.Equal(9, CreationComparison.CheckBlocks(data, start.Profile, StartCheck.History));
            Assert.Throws<InvalidDataException>(() =>
                CreationComparison.CheckBlocks(data, start.Profile, StartCheck.World, 0));
            data[offset] ^= 1;
        }
    }
}
