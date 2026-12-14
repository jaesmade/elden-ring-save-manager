using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record ChangedRange(string Region, int Offset, int Length);

public static class CreationComparison
{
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
