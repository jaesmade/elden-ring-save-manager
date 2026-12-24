using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class V260StartTests
{
    private static byte[] Face()
    {
        var face = new byte[288];
        "FACE"u8.CopyTo(face);
        WriteInt32LittleEndian(face.AsSpan(4), 4);
        WriteInt32LittleEndian(face.AsSpan(8), face.Length);
        face[^1] = 0x45;
        return face;
    }

    [Theory]
    [InlineData(0, 9, 522, 2000000)]
    [InlineData(1, 8, 434, 7140000)]
    [InlineData(2, 7, 499, 14000000)]
    [InlineData(3, 5, 414, 1090000)]
    [InlineData(4, 6, 396, 33130000)]
    [InlineData(5, 7, 414, 16000000)]
    [InlineData(6, 10, 414, 2020000)]
    [InlineData(7, 9, 455, 9000000)]
    [InlineData(8, 9, 434, 5000000)]
    [InlineData(9, 1, 414, 11010000)]
    [InlineData(10, 7, 414, 67530000)]
    [InlineData(11, 10, 499, 8530000)]
    public void InitializesObservedStarts(byte id, int level, int hp, int rightHand)
    {
        string name = new string('星', 14) + "🌙";
        var start = V260Start.Build(id, name, 1, 0, 0, 17, Face());
        Assert.Equal(432, start.Player.Length);
        Assert.Equal(88, start.Equipment.Length);
        Assert.Equal(588, start.Profile.Length);
        Assert.Equal(hp, ReadInt32LittleEndian(start.Player.AsSpan(8)));
        Assert.Equal(level, ReadInt32LittleEndian(start.Player.AsSpan(96)));
        Assert.Equal(name, SaveReader.ReadName(start.Player.AsSpan(148)));
        Assert.Equal(new Character(name, (uint)level, TimeSpan.FromSeconds(17)), SaveReader.ReadCharacter(start.Profile));
        Assert.Equal(id, start.Profile[579]);
        Assert.Equal(rightHand, ReadInt32LittleEndian(start.Equipment.AsSpan(4)));
        Assert.Equal(rightHand, ReadInt32LittleEndian(start.Profile.AsSpan(474)));
        Assert.Equal(Face(), start.Profile[58..346]);
    }

    [Fact]
    public void RecognizesOptionTwoOnlyForTheObservedVagabondStart()
    {
        var start = V260Start.Build(0, "A", 1, 2, 0, 0, Face());
        Assert.Equal(2, start.Player[0xBA]);
        Assert.Throws<InvalidDataException>(() => V260Start.Build(0, "A", 1, 3, 0, 0, Face()));
        Assert.Throws<InvalidDataException>(() => V260Start.Build(0, "A", 0, 2, 0, 0, Face()));
        Assert.Throws<InvalidDataException>(() => V260Start.Build(1, "A", 1, 2, 0, 0, Face()));
        Assert.Throws<InvalidDataException>(() => V260Start.Build(0, "A", 1, 2, 3, 0, Face()));
    }

    [Fact]
    public void RejectsUnverifiedOrInvalidInputs()
    {
        var face = Face();
        Assert.Throws<InvalidDataException>(() => V260Start.Build(12, "A", 1, 0, 0, 0, face));
        Assert.Throws<InvalidDataException>(() => V260Start.Build(9, "A\0B", 1, 0, 0, 0, face));
        Assert.Throws<InvalidDataException>(() => V260Start.Build(9, "A", 1, 0, 4, 0, face));
        Assert.Throws<InvalidDataException>(() => V260Start.Build(9, "A", 1, 0, 0, 0, face[..^1]));
        face[8]++;
        Assert.Throws<InvalidDataException>(() => V260Start.Build(9, "A", 1, 0, 0, 0, face));
    }

    [Fact]
    public void WalksVariableItemsAndProjectilesAndDetectsIndependentChanges()
    {
        var start = V260Start.Build(1, "Az", 1, 0, 3, 30, Face());
        byte[] data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        WriteInt64LittleEndian(data.AsSpan(8), 30999);
        data[35] = 0x80;
        data[56] = 0x90;
        data[72] = 0xC0;
        const int player = 32 + 5120 * 8 + 13 + 8;
        const int equipment = player + 0x2F4;
        const int count = player + 0x94CC;
        const int face = count + 4 + 5 * 8 + 0xAC;
        start.Player.CopyTo(data, player);
        start.Equipment.CopyTo(data, equipment);
        data[count] = 5;
        Face().CopyTo(data, face);
        // A valid-looking signature elsewhere must not select the face.
        Face().CopyTo(data, equipment + 1000);
        Assert.Equal(1, CreationComparison.CheckBlocks(data, start.Profile));
        foreach (int index in new[] { 35, player + 52, equipment, count + 3, face, face + 28 })
        {
            data[index] ^= 0xF0;
            Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile));
            data[index] ^= 0xF0;
        }
        foreach (int index in new[] { 0, 34, 38, 382, 579, 580 })
        {
            start.Profile[index]++;
            Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile));
            start.Profile[index]--;
        }
    }
}
