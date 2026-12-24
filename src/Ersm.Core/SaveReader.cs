using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record Character(string Name, uint Level, TimeSpan Playtime);
public sealed record SaveSlot(int Number, Character? Character);
public sealed record SaveRoster(ulong SteamId, uint Version, IReadOnlyList<SaveSlot> Slots);

internal static class SaveLayout
{
    // PC BND4 layout, including the 16-byte MD5 at the start of each entry.
    // https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/
    internal const int SlotCount = 10;
    internal const int HeaderSize = 0x300;
    internal const int CharacterSize = 0x280010;
    internal const int GlobalSize = 0x60010;
    internal const int RegulationSize = 0x240020;
    internal const int GlobalOffset = HeaderSize + SlotCount * CharacterSize;
    internal const int FileSize = GlobalOffset + GlobalSize + RegulationSize;
    internal const int EntryCount = SlotCount + 2;
    internal const int SummaryOffset = 0x1964;
    internal const int SelectedSlot = GlobalOffset + 0x1344;
    internal const int ProfileSize = 0x24C;

    internal static int Entry(int number) => HeaderSize + (number - 1) * CharacterSize;
    internal static int Flag(int number) => GlobalOffset + SummaryOffset + number - 1;
    internal static int Profile(int number) => GlobalOffset + SummaryOffset + SlotCount + (number - 1) * ProfileSize;
}

/// <summary>Reads the PC game's load-screen profiles without opening a save for writing.</summary>
public static class SaveReader
{
    internal static byte[] ReadVerified(FileStream file, string expected)
    {
        byte[] data = new byte[FileSize];
        file.ReadExactly(data);
        if (file.Length != FileSize || Convert.ToHexStringLower(SHA256.HashData(data)) != expected)
            throw new InvalidDataException("A save changed during comparison. Use stable disposable copies.");
        return data;
    }

    public static SaveRoster ReadWithHash(string path, out string hash, ulong? expectedSteamId = null)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var roster = Read(path, expectedSteamId, digest);
        hash = Convert.ToHexStringLower(digest.GetHashAndReset());
        return roster;
    }

    public static SaveRoster Read(string path, ulong? expectedSteamId = null) =>
        Read(path, expectedSteamId, null);

    private static SaveRoster Read(string path, ulong? expectedSteamId, IncrementalHash? digest)
    {
        // Allow the game and Steam to write or replace the save during inspection.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, bufferSize: 4096, FileOptions.SequentialScan);
        if (file.Length != FileSize)
            throw new InvalidDataException("Unexpected save size. Select a complete Elden Ring PC save.");

        Span<byte> header = stackalloc byte[HeaderSize];
        file.ReadExactly(header);
        digest?.AppendData(header);
        if (!header[..4].SequenceEqual("BND4"u8) || ReadUInt32LittleEndian(header[0xC..]) != EntryCount
            || ReadUInt64LittleEndian(header[0x10..]) != 0x40 || ReadUInt64LittleEndian(header[0x20..]) != 0x20
            || ReadUInt64LittleEndian(header[0x28..]) != HeaderSize)
            throw new InvalidDataException("Unrecognized save header. Choose a standard PC .sl2 file.");

        byte[] buffer = ArrayPool<byte>.Shared.Rent(CharacterSize);
        try
        {
            SaveRoster? roster = null;
            for (int i = 0; i < EntryCount; i++)
            {
                int size = i switch
                {
                    < SlotCount => CharacterSize,
                    SlotCount => GlobalSize,
                    _ => RegulationSize
                };
                var descriptor = header.Slice(0x40 + i * 0x20, 0x20);
                if (ReadUInt64LittleEndian(descriptor[8..]) != (ulong)size
                    || ReadUInt32LittleEndian(descriptor[16..]) != file.Position)
                    throw new InvalidDataException($"Unexpected layout for save entry {i}. This format is unsupported.");

                var entry = buffer.AsSpan(0, size);
                file.ReadExactly(entry);
                digest?.AppendData(entry);
                // MD5 is the game's on-disk checksum, not a guarantee of authenticity.
                if (!entry[..16].SequenceEqual(MD5.HashData(entry[16..])))
                    throw new InvalidDataException($"Checksum mismatch in save entry {i}. Refresh or try another copy.");
                if (i == SlotCount)
                    roster = ReadGlobal(entry, expectedSteamId);
            }
            return roster!;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static SaveRoster ReadGlobal(ReadOnlySpan<byte> entry, ulong? expectedSteamId)
    {
        var version = ReadUInt32LittleEndian(entry[0x10..]);
        var steamId = ReadUInt64LittleEndian(entry[0x14..]);
        if (version == 0 || steamId == 0)
            throw new InvalidDataException("The save has no valid PC version or account information.");
        if (expectedSteamId.HasValue && expectedSteamId != steamId)
            throw new InvalidDataException("The account in this save differs from its Steam folder. Open the file separately to inspect it.");

        var summary = entry[SummaryOffset..];
        var slots = new SaveSlot[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            // Deleted characters may still have names and stats in the profile table.
            var profile = summary.Slice(SlotCount + i * ProfileSize, ProfileSize);
            slots[i] = new SaveSlot(i + 1, summary[i] switch
            {
                0 => null,
                1 => ReadCharacter(profile),
                _ => throw new InvalidDataException($"Invalid occupancy flag in slot {i + 1}.")
            });
        }
        return new SaveRoster(steamId, version, Array.AsReadOnly(slots));
    }

    internal static string ReadName(ReadOnlySpan<byte> field)
    {
        int length = 0;
        while (length < 32 && ReadUInt16LittleEndian(field[length..]) != 0)
            length += 2;
        return Encoding.Unicode.GetString(field[..length]);
    }

    internal static Character ReadCharacter(ReadOnlySpan<byte> profile)
    {
        string name = ReadName(profile);
        uint level = ReadUInt32LittleEndian(profile[0x22..]);
        uint seconds = ReadUInt32LittleEndian(profile[0x26..]);
        return new Character(name, level, TimeSpan.FromSeconds(seconds));
    }
}
