using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Offsets are relative to the complete slot entry, including its checksum.
internal readonly record struct CharacterLayout(int PlayerOffset, int StorageOffset, int HistoryOffset,
    int OwnerOffset, uint BaseVersion)
{
    private const int TrophySize = 0x34;
    internal int LegendaryWeaponsOffset => HistoryOffset - TrophySize + sizeof(uint);
    internal int LegendaryTalismansOffset => LegendaryWeaponsOffset + 0x20;
    internal int RefillOffset => PlayerOffset + V260Inventory.ProjectileCount;
    internal int EquippedIdsOffset => StorageOffset - (0x9C + 0xC + 0x12F);
    internal int DataEnd => PlayerChecksumsOffset + 0x80;
    internal int RunesOffset => PlayerOffset + 0x64;
    // The version tuple occupies the 16 bytes before the owner. Rune
    // checksums are words 5 and 6 in the player data hash.
    internal int PlayerChecksumsOffset => OwnerOffset - 16 + V260StartingTail.Checksums;
    internal int RuneChecksumsOffset => PlayerChecksumsOffset + 5 * sizeof(uint);

    // Walk the variable-length sections to the owner. A byte search can also
    // match unrelated IDs in the character's history or unused space.
    // https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/
    internal static CharacterLayout Read(ReadOnlySpan<byte> entry, ulong owner, Character? profile, uint expectedVersion)
    {
        var reader = new SlotReader(entry);
        reader.Take(16); // checksum
        uint version = reader.UInt32();
        if (version != expectedVersion)
            throw new InvalidDataException(expectedVersion == 251
                ? $"This character is v{version}. Only v251 characters can migrate to v260."
                : $"This character is v{version}. Load and save it in game as v260 before editing.");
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
        int playerOffset = entry.Length - reader.Remaining;
        var player = reader.Take(0x1B0);
        if (profile != null && (ReadUInt32LittleEndian(player[0x60..]) != profile.Level
            || SaveReader.ReadName(player[0x94..]) != profile.Name))
            throw new InvalidDataException("The character name or level differs from its load-screen profile.");

        // Effects, equipment, inventory, spells and variable projectile list.
        reader.Take(0xD0 + 3 * 0x58 + 0x1C + 0x9010 + 0x74 + 0x8C + 0x18);
        reader.Array(8);
        // Equipped items, flask, appearance, storage, gestures and regions.
        reader.Take(0x9C + 0xC + 0x12F);
        int storage = entry.Length - reader.Remaining;
        reader.Take(V260Inventory.StorageSize + 0x100);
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
        reader.Take((int)menuSize + TrophySize); // menu and trophies
        int history = entry.Length - reader.Remaining;
        reader.Take(V260StartingHistory.HistorySize);
        if (reader.UInt32() != 0x100AE || reader.UInt32() != 0x400) throw UnexpectedLayout();
        reader.Take(0x400 + 3 + 0x1A + 0x1BF9A0); // tutorials and event flags
        for (int i = 0; i < 5; i++) reader.Array(1); // world blocks
        reader.Take(0x3D + 0xF);
        if (reader.UInt32() != 2) throw UnexpectedLayout();
        reader.Take(0x20000 + 0x18); // network, weather and time

        uint previous = reader.UInt32();
        if (reader.UInt32() != previous) throw UnexpectedLayout();
        uint latest = reader.UInt32();
        bool knownHistory = (previous, latest) == (210, 0)
            || (previous == version && latest == 1 && version is 251 or 260);
        if (!knownHistory || reader.UInt32() != 0)
            throw UnexpectedLayout();
        int offset = entry.Length - reader.Remaining;
        if (ReadUInt64LittleEndian(reader.Take(8)) != owner)
            throw new InvalidDataException($"The v{version} character's Steam ID differs from its save.");
        reader.Take(0x20 + 0x32 + 0x80); // activity, DLC and player data hash
        return new(playerOffset, storage, history, offset, previous);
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
