using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record RegionDifference(int ChangedBytes, int? FirstOffset, int? LastOffset, bool AllZeroAfter);

/// <summary>Observations from two verified files, never a recipe for writing an empty slot.</summary>
public sealed record DeletionComparison(int Slot, bool LastCharacter, RegionDifference EntryData,
    RegionDifference EntryChecksum, RegionDifference LoadProfile, RegionDifference GlobalChecksum,
    int OtherChangedBytes, int? FirstOtherOffset)
{
    public static DeletionComparison Compare(string beforePath, string afterPath, int slot)
    {
        if (slot is < 1 or > SlotCount)
            throw new InvalidDataException("Choose a slot from 01 to 10.");

        using var original = File.OpenRead(beforePath);
        using var result = File.OpenRead(afterPath);
        var before = SaveReader.ReadWithHash(beforePath, out string initialHash);
        var after = SaveReader.ReadWithHash(afterPath, out string finalHash, before.SteamId);
        if (before.Version != 260 || after.Version != 260)
            throw new InvalidDataException("Compare two version 260 Steam saves.");
        if (before.Slots[slot - 1].Character == null || after.Slots[slot - 1].Character != null)
            throw new InvalidDataException("The selected slot must go from occupied to empty.");

        byte[] left = ReadVerified(original, initialHash);
        byte[] right = ReadVerified(result, finalHash);
        CharacterCopy.ValidateSlot(left.AsSpan(Entry(slot), CharacterSize), before.SteamId, true);

        // Partition the entire container. Do not assume that inactive bytes are zero,
        // or that a matching roster implies matching progress in the other entries.
        int other = 0;
        int? firstOther = null;
        int cursor = 0;
        var checksum = Inspect(Entry(slot), 16);
        var entry = Inspect(Entry(slot) + 16, CharacterSize - 16);
        var global = Inspect(GlobalOffset, 16);
        Inspect(Flag(slot), 1); // The verified rosters establish the 1 -> 0 transition.
        var profile = Inspect(Profile(slot), ProfileSize);
        CheckGap(FileSize);
        return new(slot, before.Slots.Count(s => s.Character != null) == 1,
            entry, checksum, profile, global, other, firstOther);

        RegionDifference Inspect(int start, int size)
        {
            CheckGap(start);
            cursor = start + size;
            return Diff(start, cursor);
        }

        void CheckGap(int end)
        {
            var gap = Diff(cursor, end);
            other += gap.ChangedBytes;
            firstOther ??= gap.FirstOffset;
        }

        RegionDifference Diff(int start, int end)
        {
            int changes = 0;
            int? first = null, last = null;
            bool zero = true;
            for (int i = start; i < end; i++)
            {
                zero &= right[i] == 0;
                if (left[i] == right[i]) continue;
                first ??= i;
                last = i;
                changes++;
            }
            return new(changes, first, last, zero);
        }
    }

    private static byte[] ReadVerified(FileStream file, string expected)
    {
        byte[] data = new byte[FileSize];
        file.ReadExactly(data);
        if (file.Length != FileSize || Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(data)) != expected)
            throw new InvalidDataException("A save changed during comparison. Use stable disposable copies.");
        return data;
    }
}
