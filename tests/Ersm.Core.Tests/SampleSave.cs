using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

// Synthetic PC container with absolute offsets independent of the parser.
// Only the load-screen fields and synthetic slot markers used by tests are populated.
public sealed class SampleSave
{
    public byte[] Bytes { get; } = new byte[28_967_888];

    public SampleSave(ulong account = 76561198000000001)
    {
        "BND4"u8.CopyTo(Bytes);
        Bytes[12] = 12;
        Bytes[16] = 64;
        Bytes[32] = 32;
        WriteUInt64LittleEndian(Bytes.AsSpan(40), 768);
        WriteUInt32LittleEndian(Bytes.AsSpan(0x19003B0), 260);
        WriteUInt64LittleEndian(Bytes.AsSpan(0x19003B4), account);
    }

    public void SetCharacter(int slot, string name, uint level, uint seconds, bool active = true)
    {
        Bytes[0x1901D04 + slot - 1] = (byte)(active ? 1 : 0);
        var body = Bytes.AsSpan(784 + (slot - 1) * 2621456, 2621440);
        WriteUInt32LittleEndian(body, 260);
        WriteUInt64LittleEndian(body[8..], seconds * 1000UL);
        // Variable position, with BaseVersion immediately before the slot owner.
        var tail = body[(2000000 + slot * 7)..];
        WriteUInt32LittleEndian(tail, 260);
        WriteUInt32LittleEndian(tail[4..], 260);
        WriteUInt32LittleEndian(tail[8..], 1);
        Bytes.AsSpan(0x19003B4, 8).CopyTo(tail[16..]);
        var profile = Bytes.AsSpan(0x1901D0E + 588 * (slot - 1), 588);
        profile.Clear();
        Encoding.Unicode.GetBytes(name, profile);
        WriteUInt32LittleEndian(profile[34..], level);
        WriteUInt32LittleEndian(profile[38..], seconds);
    }

    public void Write(string path)
    {
        int offset = 768;
        for (int i = 0; i < 12; i++)
        {
            int length = i switch { 10 => 393232, 11 => 2359328, _ => 2621456 };
            WriteInt64LittleEndian(Bytes.AsSpan(72 + i * 32), length);
            WriteInt32LittleEndian(Bytes.AsSpan(80 + i * 32), offset);
            MD5.HashData(Bytes.AsSpan(offset + 16, length - 16), Bytes.AsSpan(offset, 16));
            offset += length;
        }
        File.WriteAllBytes(path, Bytes);
    }
}
