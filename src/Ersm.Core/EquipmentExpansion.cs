using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// All instance types share the same 5,120 low indices. The generation of
// the next free index advances across the 0xFF -> 0x80 wrap.
internal sealed class EquipmentPool
{
    private readonly uint[] _handles;
    internal int[] Blanks { get; }
    internal bool TaggedAshes { get; }
    internal bool Expansion { get; }
    internal ushort SavedLegendaryBits { get; }
    internal byte SavedTalismanBits { get; }
    internal bool UsesExtraMemory { get; }
    internal IReadOnlyList<GearOption> Catalog { get; }

    internal EquipmentPool(Dictionary<uint, int> offsets, List<int> blanks, ReadOnlySpan<byte> entry,
        CharacterLayout layout)
    {
        Blanks = blanks.ToArray();
        SavedLegendaryBits = ReadUInt16LittleEndian(entry[layout.LegendaryWeaponsOffset..]);
        SavedTalismanBits = entry[layout.LegendaryTalismansOffset];
        var player = entry[layout.PlayerOffset..];
        int slots = 2 + player[0xBD];
        UsesExtraMemory = slots > 10;
        for (int i = slots; i < 12; i++)
            if (ReadUInt32LittleEndian(player[(0x93B4 + 8 * i)..]) is not (0 or uint.MaxValue))
                UsesExtraMemory = true;
        var flags = entry[(layout.OwnerOffset + 0x28)..];
        Expansion = flags[1] == 1;
        Catalog = Infusions.Catalog(Expansion, flags[3] == 1);
        var used = new bool[V260Inventory.ItemCount];
        int[] highest = Enumerable.Repeat(-1, 128).ToArray();
        foreach (var (handle, pos) in offsets)
        {
            int index = (int)(handle & 0xFFFF);
            used[index] = true;
            int gen = (int)(handle >> 16 & 0x7F);
            highest[gen] = Math.Max(highest[gen], index);
            if (handle >> 28 == 12 && (ReadUInt32LittleEndian(entry[(pos + 4)..]) >> 28) == 8)
                TaggedAshes = true;
        }

        // Choose the last occupied generation before the widest unused run.
        int newest = 0, gap = -1;
        for (int gen = 0; gen < highest.Length; gen++)
        {
            if (highest[gen] < 0) continue;
            int distance = 1;
            while (distance < 128 && highest[(gen + distance) % 128] < 0) distance++;
            if (distance > gap) (gap, newest) = (distance, gen);
        }

        int first = highest[newest] + 1;
        var free = new List<uint>();
        for (int step = 0; step < used.Length; step++)
        {
            int index = (first + step) % used.Length;
            if (used[index]) continue;
            int gen = 0x80 + (newest + (first + step) / used.Length) % 128;
            free.Add((uint)(gen << 16 | index));
        }
        _handles = free.ToArray();
    }

    internal uint Next(int position, uint kind)
    {
        if ((uint)position >= _handles.Length || position >= Blanks.Length)
            throw new InvalidDataException("This character’s equipment table is full.");
        return kind | _handles[position];
    }
}

// An 8-byte blank can become an Ash of War without growth. A weapon
// needs another 13 bytes, armor another 8. Preserve all other records,
// including unused data, while keeping new Ashes ahead of weapons.
internal sealed class EquipmentExpansion
{
    private readonly int[] _removed;
    private readonly byte[] _ashes;
    private readonly byte[] _gear;
    private readonly int _player;
    private readonly int _end;
    private const int Table = 0x30;
    internal int Growth => _gear.Length + _ashes.Length - _removed.Length * 8;
    internal int NewGearOffset => _player + Growth - _gear.Length;

    internal EquipmentExpansion(EquipmentPool pool, EquipmentPiece[] pieces, CharacterLayout layout, int refillGrowth)
    {
        _player = layout.PlayerOffset;
        _end = layout.DataEnd + refillGrowth;
        var links = pieces.Where(p => p.NewAsh).ToArray();
        var gear = pieces.Where(p => p.NewRecord).ToArray();
        _removed = pool.Blanks[^(links.Length + gear.Length)..];
        _ashes = new byte[links.Length * 8];
        _gear = new byte[gear.Sum(p => p.Kind == EquipmentKind.Hand ? 21 : 16)];
        for (int i = 0; i < links.Length; i++)
        {
            WriteUInt32LittleEndian(_ashes.AsSpan(i * 8), links[i].GemHandle);
            WriteUInt32LittleEndian(_ashes.AsSpan(i * 8 + 4), (pool.TaggedAshes ? 0x80000000u : 0) | links[i].AshId);
        }
        int offset = 0;
        foreach (var piece in gear)
        {
            WriteUInt32LittleEndian(_gear.AsSpan(offset), piece.Handle);
            WriteUInt32LittleEndian(_gear.AsSpan(offset + 4), piece.TaggedId);
            if (piece.Kind == EquipmentKind.Hand) WriteUInt32LittleEndian(_gear.AsSpan(offset + 16), piece.GemHandle);
            offset += piece.Kind == EquipmentKind.Hand ? 21 : 16;
        }
    }

    internal int Translate(int position)
    {
        if (position < Table || position >= _end) return position;
        if (position >= _player) return position + Growth;
        int index = Array.BinarySearch(_removed, position);
        if (index >= 0) throw new InvalidDataException("Overlapping equipment edit.");
        return position + _ashes.Length - (~index) * 8;
    }

    internal void Apply(Span<byte> entry)
    {
        if (_end + Growth > entry.Length)
            throw new InvalidDataException("Not enough room for the new equipment records.");
        byte[] original = entry[Table.._player].ToArray();
        entry[_player.._end].CopyTo(entry[(_player + Growth)..]);
        _ashes.CopyTo(entry[Table..]);
        int src = Table;
        int dest = Table + _ashes.Length;
        foreach (int pos in _removed)
        {
            if (ReadUInt32LittleEndian(original.AsSpan(pos - Table)) != 0)
                throw new InvalidDataException("The reserved item record is occupied.");
            original.AsSpan(src - Table, pos - src).CopyTo(entry[dest..]);
            dest += pos - src;
            src = pos + 8;
        }
        original.AsSpan(src - Table).CopyTo(entry[dest..]);
        if (dest + _player - src != NewGearOffset) throw new InvalidDataException("Invalid equipment table size.");
        _gear.CopyTo(entry[NewGearOffset..]);
    }
}
