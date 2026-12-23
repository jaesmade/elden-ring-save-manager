using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record ChangedRange(string Region, int Offset, int Length);

public static class CreationComparison
{
    // Return the observed class ID only after comparing all three generated regions.
    public static byte VerifyStart(string path, int slot)
    {
        if (slot is < 1 or > SlotCount)
            throw new InvalidDataException("Choose a slot from 01 to 10.");
        using var file = File.OpenRead(path);
        var roster = SaveReader.ReadWithHash(path, out string hash);
        if (roster.Version != 260 || roster.Slots[slot - 1].Character == null)
            throw new InvalidDataException("Choose an occupied slot in a v260 save.");
        var bytes = SaveReader.ReadVerified(file, hash);
        var entry = bytes.AsSpan(Entry(slot), CharacterSize);
        CharacterCopy.ValidateSlot(entry, roster.SteamId, true);
        return CheckBlocks(entry[16..], bytes.AsSpan(Profile(slot), ProfileSize));
    }

    internal static byte CheckBlocks(ReadOnlySpan<byte> data, ReadOnlySpan<byte> profile)
    {
        if (data.Length != CharacterSize - 16 || profile.Length != ProfileSize || ReadUInt32LittleEndian(data) != 260)
            throw new InvalidDataException("Expected a complete v260 slot and profile.");

        // All 5120 item records fit in a full slot even at their maximum size.
        int cursor = 32;
        for (int i = 0; i < 5120; i++)
        {
            cursor += (ReadUInt32LittleEndian(data[cursor..]) >> 28) switch
            {
                0 or 12 => 8,
                8 => 21,
                9 => 16,
                _ => throw new InvalidDataException("Unknown item record in the starting slot.")
            };
        }
        var player = data.Slice(cursor, V260Start.PlayerSize);
        var equipment = data.Slice(cursor + 0x2F4, V260Start.EquipmentSize);
        var projectiles = data[(cursor + 0x94CC)..];
        uint count = ReadUInt32LittleEndian(projectiles);
        const int faceBase = 4 + 0x9C + 0x10;
        if (count > (projectiles.Length - faceBase - V260Start.FaceSize) / 8)
            throw new InvalidDataException("Invalid projectile list length.");
        var face = projectiles.Slice(faceBase + (int)count * 8, V260Start.FaceSize);
        ulong seconds = ReadUInt64LittleEndian(data[8..]) / 1000;
        if (seconds > uint.MaxValue) throw new InvalidDataException("Invalid slot playtime.");
        byte classId = player[0xB7];
        var built = V260Start.Build(classId, SaveReader.ReadName(player[0x94..]), player[0xB6],
            player[0xBA], player[0xBB], (uint)seconds, face);
        Check("Player data", player, built.Player);
        Check("Equipment IDs", equipment, built.Equipment);
        Check("Load-screen profile", profile, built.Profile);
        return classId;

        static void Check(string region, ReadOnlySpan<byte> actual, ReadOnlySpan<byte> expected)
        {
            int match = actual.CommonPrefixLength(expected);
            if (match != expected.Length)
                throw new InvalidDataException($"{region} differs from starting defaults at +0x{match:X}.");
        }
    }

    // Stream offsets only. Even highly fragmented differences need bounded memory.
    public static IEnumerable<ChangedRange> Compare(string first, string second, int slot, bool variants = false)
    {
        if (slot is < 1 or > SlotCount)
            throw new InvalidDataException("Choose a slot from 01 to 10.");

        using var original = File.OpenRead(first);
        using var result = File.OpenRead(second);
        var before = SaveReader.ReadWithHash(first, out string initialHash);
        var after = SaveReader.ReadWithHash(second, out string finalHash, before.SteamId);
        if (before.Version != 260 || after.Version != 260)
            throw new InvalidDataException("Compare two version 260 Steam saves.");
        if ((before.Slots[slot - 1].Character != null) != variants || after.Slots[slot - 1].Character == null)
            throw new InvalidDataException(variants ? "Both variants must occupy the selected slot."
                : "The selected slot must go from empty to occupied.");

        byte[] left = SaveReader.ReadVerified(original, initialHash);
        byte[] right = SaveReader.ReadVerified(result, finalHash);
        if (variants) CharacterCopy.ValidateSlot(left.AsSpan(Entry(slot), CharacterSize), before.SteamId, true);
        CharacterCopy.ValidateSlot(right.AsSpan(Entry(slot), CharacterSize), after.SteamId, true);

        int cursor = 0;
        foreach (var (region, end) in new (string, int)[]
        {
            ("Other", Entry(slot)),
            ("EntryChecksum", Entry(slot) + 16),
            ("Character", Entry(slot) + CharacterSize),
            ("Other", GlobalOffset),
            ("GlobalChecksum", GlobalOffset + 16),
            ("Other", Flag(slot)),
            ("Occupancy", Flag(slot) + 1),
            ("Other", Profile(slot)),
            ("Profile", Profile(slot) + ProfileSize),
            ("Other", FileSize)
        })
        {
            while (cursor < end)
            {
                if (left[cursor] == right[cursor])
                {
                    cursor++;
                    continue;
                }
                int start = cursor++;
                while (cursor < end && left[cursor] != right[cursor]) cursor++;
                yield return new(region, start, cursor - start);
            }
        }
    }
}
