using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

// Synthetic PC container with absolute offsets independent of the parser.
// Only the fields used by the relevant layout checks are populated.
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

    public void SetNativeCharacter(int slot, string name, byte classId = 0, byte gift = 0)
    {
        var option = V260CreationOption.All.First(t => t.ClassId == classId && t.Gift == gift);
        ulong account = ReadUInt64LittleEndian(Bytes.AsSpan(0x19003B4));
        var payload = V260NativeStart.Build(option, slot, name, account, new byte[16]);
        Bytes[SaveLayout.Flag(slot)] = 1;
        payload.Entry.CopyTo(Bytes, SaveLayout.Entry(slot));
        payload.Profile.CopyTo(Bytes, SaveLayout.Profile(slot));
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

    public int SetV251Character(int slot, bool olderHistory = false)
    {
        WriteUInt32LittleEndian(Bytes.AsSpan(0x19003B0), 251);
        SetCharacter(slot, "Mira", 71, 600);
        int start = 784 + (slot - 1) * 2621456;
        var body = Bytes.AsSpan(start, 2621440);
        body[16..].Clear();
        WriteUInt32LittleEndian(body, 251);
        WriteUInt32LittleEndian(body[32..], 0x80000001);
        WriteUInt32LittleEndian(body[53..], 0x90000001);
        WriteUInt32LittleEndian(body[69..], 0xC0000001);
        WriteUInt32LittleEndian(body[(0xA035 + 0x60)..], 71);
        Encoding.Unicode.GetBytes("Mira", body[(0xA035 + 0x94)..]);
        WriteUInt32LittleEndian(body[0x13501..], 2); // projectiles
        WriteUInt32LittleEndian(body[0x197FC..], 1); // regions
        int shift = olderHistory ? 0x44 + 0x1000 : 0;
        if (!olderHistory)
        {
            body[0x1982C] = 1; // bloodstain
            WriteUInt32LittleEndian(body[0x1987D..], 0x1000); // menu
        }
        WriteUInt32LittleEndian(body[(0x35E3D - shift)..], 0x100AE);
        WriteUInt32LittleEndian(body[(0x35E41 - shift)..], 0x400);
        WriteUInt32LittleEndian(body[(0x1F5C02 - shift)..], 37); // first world block
        WriteUInt32LittleEndian(body[(0x1F5C87 - shift)..], 2);
        int owner = 0x215CB3 - shift;
        uint version = olderHistory ? 210u : 251u;
        WriteUInt32LittleEndian(body[(owner - 16)..], version);
        WriteUInt32LittleEndian(body[(owner - 12)..], version);
        body[owner - 8] = (byte)(olderHistory ? 0 : 1);
        Bytes.AsSpan(0x19003B4, 8).CopyTo(body[owner..]);
        // Matching bytes in event data must never drive the owner edit.
        body.Slice(owner - 16, 24).CopyTo(body[0x100000..]);
        body[owner + 40] = 1;
        body[^1] = 0xAB;
        return start + owner;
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
