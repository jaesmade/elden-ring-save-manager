using static System.Buffers.Binary.BinaryPrimitives;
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
        => ReadOwnerOffset(entry, owner, profile, upgraded: false);

    // The first in-game save can advance the slot version to v260 while
    // retaining its v210 base history. This path never rewrites the owner.
    internal static void ValidateUpgradedSwap(ReadOnlySpan<byte> entry, ulong owner, Character profile)
    {
        RequireSteamId(owner);
        ReadOwnerOffset(entry, owner, profile, upgraded: true);
    }

    // Walk the variable-length sections to the owner. A byte search can also
    // match unrelated IDs in the character's history or unused space.
    // https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/
    private static int ReadOwnerOffset(ReadOnlySpan<byte> entry, ulong owner, Character? profile, bool upgraded)
    {
        var reader = new SlotReader(entry);
        reader.Take(16); // checksum
        uint version = reader.UInt32();
        if (upgraded && version != 260) throw UnexpectedLayout();
        if (!upgraded && version != 251)
            throw new InvalidDataException($"This character is v{version}. Only v251 characters can migrate to v260.");
        reader.Take(28);
        for (int i = 0; i < 5120; i++)
        {
            uint handle = reader.UInt32();
            reader.Take(4); // item ID
            reader.Take((handle >> 28) switch
            {
                0 or 12 => 0,
                8 => 13,
                9 => 8,
                _ => throw UnexpectedLayout()
            });
        }
        var player = reader.Take(0x1B0);
        if (profile != null && (ReadUInt32LittleEndian(player[0x60..]) != profile.Level
            || SaveReader.ReadName(player[0x94..]) != profile.Name))
            throw new InvalidDataException("The character name or level differs from its load-screen profile.");

        // Effects, equipment, inventory, spells and variable projectile list.
        reader.Take(0xD0 + 3 * 0x58 + 0x1C + 0x9010 + 0x74 + 0x8C + 0x18);
        reader.Array(8);
        // Equipped items, flask, appearance, storage, gestures and regions.
        reader.Take(0x9C + 0xC + 0x12F + 0x6010 + 0x100);
        reader.Array(4);
        reader.Take(0x28); // horse
        switch (reader.Take(1)[0])
        {
            case 0: break;
            case 1: reader.Take(0x44); break; // bloodstain
            default: throw UnexpectedLayout();
        }
        reader.Take(8);
        if (reader.UInt32() != 0) throw UnexpectedLayout();
        uint menuSize = reader.UInt32();
        if (menuSize is not (0 or 0x1000)) throw UnexpectedLayout();
        reader.Take((int)menuSize + 0x34 + 0x1B588); // menu, trophies and history
        if (reader.UInt32() != 0x100AE || reader.UInt32() != 0x400) throw UnexpectedLayout();
        reader.Take(0x400 + 3 + 0x1A + 0x1BF9A0); // tutorials and event flags
        for (int i = 0; i < 5; i++) reader.Array(1); // world blocks
        reader.Take(0x3D + 0xF);
        if (reader.UInt32() != 2) throw UnexpectedLayout();
        reader.Take(0x20000 + 0x18); // network, weather and time

        uint previous = reader.UInt32();
        if (reader.UInt32() != previous) throw UnexpectedLayout();
        uint latest = reader.UInt32();
        bool knownHistory = (previous, latest) == (210, 0) || (!upgraded && (previous, latest) == (251, 1));
        if (!knownHistory || reader.UInt32() != 0)
            throw UnexpectedLayout();
        int offset = entry.Length - reader.Remaining;
        if (ReadUInt64LittleEndian(reader.Take(8)) != owner)
            throw new InvalidDataException($"The v{version} character's Steam ID differs from its save.");
        reader.Take(0x20 + 0x32 + 0x80); // activity, DLC and player data hash
        return offset;
    }

    private static InvalidDataException UnexpectedLayout() => new("Unrecognized character layout or version history.");

    private ref struct SlotReader(ReadOnlySpan<byte> bytes)
    {
        private ReadOnlySpan<byte> _rest = bytes;
        internal int Remaining => _rest.Length;

        internal ReadOnlySpan<byte> Take(int size)
        {
            if ((uint)size > _rest.Length) throw UnexpectedLayout();
            var result = _rest[..size];
            _rest = _rest[size..];
            return result;
        }

        internal uint UInt32() => ReadUInt32LittleEndian(Take(4));

        internal void Array(int stride)
        {
            uint count = UInt32();
            if (count > _rest.Length / stride) throw UnexpectedLayout();
            Take((int)count * stride);
        }
    }
}
