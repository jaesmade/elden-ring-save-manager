using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// A v260 container can carry older characters. Leave the slot version and its
// base-version history intact for the game to upgrade on load and save.
internal static class V251Migration
{
    internal static string?[] Inspect(FileStream source, SaveRoster roster, ulong destination)
    {
        RequireSteamId(roster.SteamId);
        RequireSteamId(destination);
        var issues = new string?[SlotCount];
        byte[] entry = new byte[CharacterSize];
        int eligible = 0;
        foreach (var slot in roster.Slots)
        {
            if (slot.Character == null) continue;
            source.Position = Entry(slot.Number);
            source.ReadExactly(entry);
            try
            {
                OwnerOffset(entry, roster.SteamId, slot.Character);
                eligible++;
            }
            catch (InvalidDataException ex) { issues[slot.Number - 1] = ex.Message; }
        }
        if (eligible == 0)
            throw new InvalidDataException($"No eligible v251 characters. {issues.FirstOrDefault(i => i != null)}".TrimEnd());
        return issues;
    }

    private static void RequireSteamId(ulong id)
    {
        if (id >> 32 != 0x01100001 || (uint)id == 0)
            throw new InvalidDataException("Migration requires valid individual Steam accounts.");
    }

    internal static int OwnerOffset(ReadOnlySpan<byte> entry, ulong owner, Character? profile = null)
        => CharacterLayout.Read(entry, owner, profile, 251).OwnerOffset;

    // The first in-game save can advance the slot version to v260 while
    // retaining its v210 base history. This path never rewrites the owner.
    internal static void ValidateUpgradedSwap(ReadOnlySpan<byte> entry, ulong owner, Character profile)
    {
        RequireSteamId(owner);
        if (CharacterLayout.Read(entry, owner, profile, 260).BaseVersion != 210)
            throw new InvalidDataException("Unrecognized upgraded character history.");
    }
}
