using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// From the end of the region list through the start of the item history.
// https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#torrent-bloodstain-and-menu-data
internal static class V260StartingMenu
{
    internal const int Size = 0x7D + 0x1000 + 0x34;

    internal static byte[] Build(float top, float right)
    {
        var data = new byte[Size];
        WriteInt32LittleEndian(data.AsSpan(0xC), -1);
        V260Start.Put(data, 0x20, [1939, 1]);
        data[0x28] = 1; // An empty bloodstain record is present.
        V260Start.Put(data, 0x59, [-1, -1, -1, 0, -1]);
        WriteInt32LittleEndian(data.AsSpan(0x79), 0x1000);
        var map = data.AsSpan(0x7D, 0x1000);
        V260Start.Put(map, 0, [0x20001, 0xFDC]);
        WriteSingleLittleEndian(map[8..], 2527.833f);
        WriteSingleLittleEndian(map[12..], top);
        WriteSingleLittleEndian(map[16..], right);
        WriteSingleLittleEndian(map[20..], 7045.611f);
        map[24] = 1;

        // Ten unused beacons followed by one hundred unused map markers.
        for (int i = 0x108; i < 0x7E8; i += 16)
        {
            WriteInt32LittleEndian(map[i..], -1);
            map[i + 13] = 1;
        }
        WriteInt64LittleEndian(map[0x7E8..], -2);
        InitializeFog(map.Slice(0x7F0, 0x1A8));
        for (int i = 0x9A0; i < 0xFC8; i += 16)
            WriteInt64LittleEndian(map[i..], -1);
        WriteUInt16LittleEndian(map[0xFE4..], ushort.MaxValue);
        // Empty trophy progress follows the menu.
        return data;
    }

    private static void InitializeFog(Span<byte> fog)
    {
        // The initial map masks were identical in all 32 starts. Map bits
        // are least-significant first, unlike the event block.
        fog.Fill(0xFF);
        ReadOnlySpan<(int Start, int Length)> clear =
        [
            (141, 20), (182, 21), (223, 21), (264, 22), (305, 24), (346, 26), (387, 27), (428, 28),
            (469, 9), (482, 16), (510, 9), (523, 17), (551, 9), (564, 16), (592, 29), (633, 29),
            (674, 15), (692, 11), (715, 15), (733, 10), (756, 15), (775, 8), (797, 15), (819, 2),
            (838, 15), (856, 1), (862, 4), (879, 28), (921, 27), (963, 27), (1004, 28), (1045, 28),
            (1088, 27), (1130, 26), (1171, 26), (1212, 26), (1253, 26), (1295, 5), (1303, 16),
            (1336, 3), (1346, 13), (1390, 5), (1617, 7), (3305, 23)
        ];
        foreach (var range in clear) ClearBits(fog, range.Start, range.Length);
        for (int row = 0; row < 24; row++) ClearBits(fog, 2045 + row * 41, 20);

        static void ClearBits(Span<byte> mask, int start, int count)
        {
            for (int bit = start; bit < start + count; bit++)
                mask[bit / 8] &= (byte)~(1 << (bit % 8));
        }
    }
}
