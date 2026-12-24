using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Observed offline v260 starting layout from the tutorial header through world time.
// https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/
internal static class V260StartingWorld
{
    internal const int Map = 0x0A010000;
    private const int TutorialSize = 8 + 0x400;
    private const int Events = TutorialSize + 0x1D;
    private const int Blocks = Events + V260StartingEvents.Size;
    private const int Position = Blocks + 0xEC;
    private const int Network = Position + 0x50;
    private const int Graces = Network + 0x44;
    private const int GraceCount = 7;
    private const int GraceSize = 20;
    private const int FirstGrace = 10001952;
    private const int Weather = Network + 0x20000;
    private const int EnvironmentSize = 24;
    internal const int Size = Weather + EnvironmentSize;

    internal readonly record struct Parameters(int Lot, V260StartingEvents.Variant Events, float X, float Y, float Z,
        float Heading, int WeatherTimer, int Hour, int Minute, int Second);

    internal static byte[] Build(Parameters values, byte gift = 0, byte classId = 0)
    {
        // Only accept the observed vicinity of the starting point. Positive
        // range checks also reject NaN and infinities. These are sample bounds,
        // not general limits on positions or time in a playable character.
        if (values.X is not (>= -33.56f and <= -33.17f)
            || values.Y is not (>= 39.08f and <= 39.09f)
            || values.Z is not (>= -179.29f and <= -179.07f)
            || values.Heading is not (>= -2.077f and <= -2.076f))
            throw new InvalidDataException("Position differs from the observed starts.");
        if (values.Lot is < 0 or > 99 || values.WeatherTimer is < 0 or > 100000
            || values.Hour != 23 || values.Minute is < 0 or > 59 || values.Second is < 0 or > 59)
            throw new InvalidDataException("Unexpected world state, weather timer or starting time.");

        var data = new byte[Size];
        V260Start.Put(data, 0, [0x100AE, 0x400]); // empty tutorial list
        WriteInt32LittleEndian(data.AsSpan(TutorialSize + 7), -1);
        data[TutorialSize + 12] = 8;
        WriteInt32LittleEndian(data.AsSpan(Events - 4), values.Lot);
        V260StartingEvents.Initialize(data.AsSpan(Events, V260StartingEvents.Size), values.Events, gift, classId);
        WriteWorldBlocks(data.AsSpan(Blocks, Position - Blocks));

        var position = data.AsSpan(Position);
        WriteSingleLittleEndian(position, values.X);
        WriteSingleLittleEndian(position[4..], values.Y);
        WriteSingleLittleEndian(position[8..], values.Z);
        WriteInt32LittleEndian(position[12..], Map);
        WriteSingleLittleEndian(position[20..], values.Heading);
        position[0x20] = 1;
        position[0x3E] = 1;
        WriteInt32LittleEndian(position[0x3F..], 0x98C574);
        WriteInt32LittleEndian(position[0x4C..], 2);

        WriteOfflineState(data.AsSpan(Network, Weather - Network));
        V260Start.Put(data, Weather, [10, values.WeatherTimer, 0, values.Hour, values.Minute, values.Second]);
        return data;
    }

    private static void WriteOfflineState(Span<byte> buffer)
    {
        // NetMan chunks have a packed type/version, a byte count and a list
        // terminated by (0xFFFF, 0). Fresh offline starts have no messages.
        const int end = 0xFFFF;
        V260Start.Put(buffer, 0, [2, 8, end, 0, 5, 8, end, 0, (2 << 16) | 6, 8, end, 0]);
        V260Start.Put(buffer, 0x30, [8, 12 + GraceCount * GraceSize + 8, 1, 1, 1]);
        int cursor = Graces - Network;
        for (int i = GraceCount - 1; i >= 0; i--)
        {
            V260Start.Put(buffer, cursor, [0, 12, FirstGrace + i, 0, unchecked((int)0xFF000000)]);
            cursor += GraceSize;
        }
        V260Start.Put(buffer, cursor, [end, 0, 9, 8, end, 0, (1 << 16) | 7, 8, end, 0, end, 0]);
    }

    private static void MatchGraceOrder(ReadOnlySpan<byte> data, Span<byte> expected)
    {
        // The game can reorder the records. Accept only a permutation of
        // the seven observed IDs. All progress fields remain generated.
        int seen = 0;
        for (int i = 0; i < GraceCount; i++)
        {
            int offset = Graces + i * GraceSize + 8;
            int id = ReadInt32LittleEndian(data[offset..]);
            if (id is < FirstGrace or >= FirstGrace + GraceCount || (seen & (1 << (id - FirstGrace))) != 0)
                throw new InvalidDataException("Unexpected or duplicate starting Site of Grace.");
            seen |= 1 << (id - FirstGrace);
            WriteInt32LittleEndian(expected[offset..], id);
        }
    }

    private static void WriteWorldBlocks(Span<byte> blocks)
    {
        // Five length-prefixed blocks. The first and last contain an empty list.
        WriteInt32LittleEndian(blocks, 4);
        WriteInt32LittleEndian(blocks[8..], 0x60);
        var area = blocks.Slice(12, 0x60);
        "CHR "u8.CopyTo(area);
        WriteInt32LittleEndian(area[4..], 0x21042700);
        "CSBC"u8.CopyTo(area[0x10..]);
        V260Start.Put(area, 0x14, [0x0A000000, 0x30, (237 << 14) | 5]);
        for (int i = 0; i < 4; i++)
            WriteInt32LittleEndian(area[(0x20 + i * 4)..], Part(3000, 9123 + i));
        WriteInt32LittleEndian(area[0x30..], Part(4210, 9020));
        "CSBC"u8.CopyTo(area[0x40..]);
        V260Start.Put(area, 0x44, [Map, 16, 2 << 14]);
        "CSBC"u8.CopyTo(area[0x50..]);
        WriteInt32LittleEndian(area[0x54..], -1);

        Geometry(blocks[0x6C..], "MOEG"u8);
        Geometry(blocks[0xA8..], "FOEG"u8);
        WriteInt32LittleEndian(blocks[0xE4..], 4);

        static int Part(int model, int instance) => (1 << 30) | (model << 16) | (instance << 2) | 3;

        static void Geometry(Span<byte> block, ReadOnlySpan<byte> signature)
        {
            WriteInt32LittleEndian(block, 0x38);
            signature.CopyTo(block[4..]);
            V260Start.Put(block, 8, [0x21042600, 0x0A000000, 16, 0, 2248, Map, 16, 0, 260, -1]);
        }
    }

    internal static void Verify(ReadOnlySpan<byte> data, byte gift = 0, byte classId = 0)
    {
        if (data.Length < Size)
            throw new InvalidDataException("Truncated v260 world state.");

        // Only the inputs that varied across captures may come from the sample.
        // Block lengths, map, event flags, position metadata and environment
        // defaults must match the generated layout at the expected offsets.
        var position = data[Position..];
        var environment = data[Weather..];
        var variant = V260StartingEvents.ReadVariant(data.Slice(Events, V260StartingEvents.Size));
        var expected = Build(new(ReadInt32LittleEndian(data[(Events - 4)..]), variant,
            ReadSingleLittleEndian(position), ReadSingleLittleEndian(position[4..]),
            ReadSingleLittleEndian(position[8..]), ReadSingleLittleEndian(position[20..]),
            ReadInt32LittleEndian(environment[4..]), ReadInt32LittleEndian(environment[12..]),
            ReadInt32LittleEndian(environment[16..]), ReadInt32LittleEndian(environment[20..])), gift, classId);

        MatchGraceOrder(data, expected);
        int match = data.CommonPrefixLength(expected);
        if (match != expected.Length)
            throw new InvalidDataException($"World state differs at +0x{match:X} from the tutorial header.");
    }
}
