using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Native v260 PC layout directly after world time.
// https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#playergamedatahash-0x80
internal static class V260StartingTail
{
    private const int Content = 0x38;
    internal const int Checksums = Content + 0x32;
    internal const int Size = Checksums + 0x80;

    internal static byte[] Build(V260Start start, ulong owner)
    {
        if (owner >> 32 != 0x01100001 || (uint)owner == 0)
            throw new InvalidDataException("Native creation requires an individual Steam account.");
        var data = new byte[Size];
        V260Start.Put(data, 0, [260, 260, 1, 0]);
        WriteUInt64LittleEndian(data.AsSpan(16), owner);
        data[24] = 1; // First activity in progress.
        data.AsSpan(Content, 4).Fill(1); // Only the captured DLC configuration is supported.
        WritePlayerChecksums(data.AsSpan(Checksums), start);
        return data;
    }

    private static void WritePlayerChecksums(Span<byte> output, V260Start start)
    {
        var player = start.Player.AsSpan();
        WriteUInt32LittleEndian(output, Checksum(player.Slice(0x60, 4)));
        WriteUInt32LittleEndian(output[4..], V260Stats.AttributeChecksum(player));
        WriteUInt32LittleEndian(output[8..], V260Stats.ClassChecksum(player[0xB7]));
        WriteUInt32LittleEndian(output[12..], Checksum(player.Slice(0xB8, 1)));
        // Entry 4 is unused. Keep it and the unused trailing bytes zero.
        WriteUInt32LittleEndian(output[20..], Checksum(player.Slice(0x64, 4)));
        WriteUInt32LittleEndian(output[24..], Checksum(player.Slice(0x68, 4)));
        WriteUInt32LittleEndian(output[28..], WeaponChecksum(start.Equipment));
        WriteUInt32LittleEndian(output[32..], ArmorChecksum(start.Equipment));

        // Ten quick items followed by six pouch slots. The checksum uses
        // untagged item IDs even though the inventory stores handles.
        Span<byte> items = stackalloc byte[16 * 4];
        items.Fill(0xFF);
        if (start.Keepsake is { Slot: V260Keepsake.Placement.QuickItem } quick)
            WriteUInt32LittleEndian(items, quick.ItemId);
        WriteInt32LittleEndian(items[40..], 115);
        WriteUInt32LittleEndian(output[36..], Checksum(items));
        items.Fill(0xFF);
        for (int i = 0; i < start.Spells.Length; i++)
            WriteUInt32LittleEndian(items[(i * 4)..], start.Spells[i]);
        WriteUInt32LittleEndian(output[40..], Checksum(items[..(14 * 4)]));
    }

    internal static uint WeaponChecksum(ReadOnlySpan<byte> equipment) =>
        Equipment(equipment, [0, 2, 4, 1, 3, 5, 6, 8, 7, 9]);

    internal static uint ArmorChecksum(ReadOnlySpan<byte> equipment) =>
        Equipment(equipment, [12, 13, 14, 15, 17, 18, 19, 20, 21]);

    private static uint Equipment(ReadOnlySpan<byte> equipment, ReadOnlySpan<int> order)
    {
        Span<byte> ids = stackalloc byte[order.Length * 4];
        for (int i = 0; i < order.Length; i++)
            equipment.Slice(order[i] * 4, 4).CopyTo(ids[(i * 4)..]);
        return Checksum(ids);
    }

    // The game stores twice the Adler-32 value, truncated to a 32-bit word.
    internal static uint Checksum(ReadOnlySpan<byte> bytes)
    {
        uint low = 1, high = 0;
        foreach (byte value in bytes)
        {
            low = (low + value) % 65521;
            high = (high + low) % 65521;
        }
        return ((high << 16) | low) << 1;
    }
}
