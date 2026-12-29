using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// WorldMapPieceParam openTravelArea and MenuSaveLoad grid references:
// https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager
// data/map_pieces.py, editors/map_unlock.py and resources/eventflag_bst.txt.
public sealed record MapReveal(int Id, string Name, string Area, bool Revealed)
{
    public bool FogOnly => Id < 0;
    public bool Expansion => Math.Abs(Id) >= 62080;

    private sealed record Piece(int Flag, string Name, int Left, int Top, int Right, int Bottom)
    {
        internal bool Dlc => Flag >= 62080;
        internal string Area => Dlc ? "Realm of Shadow" : Flag >= 62060 ? "Underground" : "Surface";

        // Shared surface/underground grid. Each row runs west to east.
        internal IEnumerable<int> Cells()
        {
            int x = Dlc ? 4000 : 5928, y = Dlc ? 20624 : 10232;
            for (int r = (y - Bottom) >> 8; r <= (y - Top) >> 8; r++)
                for (int col = (Left - x) >> 8; col <= (Right - x) >> 8; col++)
                {
                    int bit = r * 41 + col;
                    if (bit >= (Dlc ? 1681 : 0) && bit < (Dlc ? FogBits : 1681)) yield return bit;
                }
        }
    }

    private static readonly Piece[] Pieces =
    [
        new(62010, "West Limgrave", 1877, 5922, 4895, 7902),
        new(62011, "Weeping Peninsula", 3041, 7341, 5089, 9096),
        new(62012, "East Limgrave", 3982, 5669, 5544, 7718),
        new(62020, "East Liurnia", 1907, 3344, 4154, 6688),
        new(62021, "North Liurnia", 1392, 3954, 2784, 5834),
        new(62022, "West Liurnia", 150, 3155, 2629, 6640),
        new(62030, "Altus Plateau", 2607, 1971, 4377, 4810),
        new(62031, "Leyndell", 3432, 2687, 4979, 5636),
        new(62032, "Mt. Gelmir", 1354, 1694, 3194, 3701),
        new(62040, "Caelid", 4724, 6002, 7194, 7956),
        new(62041, "Dragonbarrow", 4644, 4979, 7189, 6646),
        new(62050, "West Mountaintops", 4559, 1644, 7659, 5701),
        new(62051, "East Mountaintops", 5719, 519, 8704, 4356),
        new(62052, "Consecrated Snowfield", 2674, 0, 7499, 3316),
        new(62060, "Ainsel River", 876, 2750, 3779, 6056),
        new(62061, "Lake of Rot", 216, 3350, 2444, 6696),
        new(62062, "Mohgwyn Palace", 3526, 6175, 6889, 8493),
        new(62063, "Siofra River", 3467, 4814, 6834, 7333),
        new(62064, "Deeproot Depths", 2187, 1455, 5779, 5063),
        new(62080, "Gravesite Plain", 3037, 4606, 5368, 6988),
        new(62081, "Scadu Altus", 4915, 1869, 7880, 5662),
        new(62082, "Southern Shore", 3037, 5668, 7880, 7803),
        new(62083, "Rauh Ruins", 3037, 1869, 5287, 4921),
        new(62084, "Abyssal Woods", 5315, 4648, 7880, 6133)
    ];

    // Last eight bytes of the 0x1A8 block are reserved.
    private const int FogBits = 0x1A0 * 8;
    private const int Fog = 0x7F0;
    internal static int Menu(CharacterLayout layout) => layout.HistoryOffset - 0x1034;
    private static int Bit(int flag) => flag - 50000;

    internal static IReadOnlyList<MapReveal> Read(ReadOnlySpan<byte> entry, CharacterLayout layout, bool dlc)
    {
        int offset = Menu(layout);
        if (ReadInt32LittleEndian(entry[(offset - 4)..]) != 0x1000 ||
            ReadInt32LittleEndian(entry[offset..]) != 0x20001 ||
            ReadInt32LittleEndian(entry[(offset + 4)..]) != 0xFDC) return [];
        var result = new List<MapReveal>();
        var fog = entry.Slice(offset + Fog, FogBits / 8).ToArray();
        foreach (var p in Pieces)
        {
            if (p.Dlc && !dlc) continue;
            int bit = Bit(p.Flag);
            bool open = (entry[Grace.Events(layout) + bit / 8] & (128 >> (bit % 8))) != 0;
            result.Add(new(p.Flag, p.Name, p.Area, open));
            result.Add(new(-p.Flag, p.Name, p.Area, p.Cells().All(i => (fog[i / 8] & (1 << (i % 8))) != 0)));
        }
        return result.AsReadOnly();
    }

    internal static void RevealAll(CharacterPayload payload, ulong owner)
    {
        var entry = payload.Entry.AsSpan();
        var layout = CharacterLayout.Read(entry, owner, payload.Slot.Character, 260);
        bool dlc = entry[layout.OwnerOffset + 0x29] == 1;
        var maps = Read(entry, layout, dlc);
        if (maps.Count == 0) throw new InvalidDataException("Unsupported starting map layout.");
        var menu = entry.Slice(Menu(layout), 0x1000);
        Apply(menu, entry[Grace.Events(layout)..], maps.Where(m => !m.FogOnly).ToArray());

        // Clear gaps between fragment rectangles too. The grids share a boundary byte.
        int end = dlc ? FogBits : 1681;
        for (int bit = 0; bit < end; bit++)
            menu[Fog + bit / 8] |= (byte)(1 << (bit % 8));
        System.Security.Cryptography.MD5.HashData(entry[16..], entry[..16]);
    }

    internal static void Apply(Span<byte> menu, Span<byte> events, IReadOnlyList<MapReveal> changes)
    {
        foreach (var change in changes)
        {
            var p = Pieces.Single(p => p.Flag == Math.Abs(change.Id));
            foreach (int cell in p.Cells()) menu[Fog + cell / 8] |= (byte)(1 << (cell % 8));
            if (change.FogOnly) continue;
            Set(events, p.Flag);
            if (p.Dlc) { Set(events, 62002); Set(events, 82002); }
            else if (p.Flag >= 62060) Set(events, 82001);

            var bounds = menu[(p.Dlc ? 0x48 : 8)..];
            if (bounds[16] > 1) throw new InvalidDataException("Unknown map bounds state.");
            int[] edges = [p.Left, p.Top, p.Right, p.Bottom];
            for (int i = 0; i < 4; i++)
            {
                var field = bounds[(i * 4)..];
                float old = ReadSingleLittleEndian(field);
                float value = edges[i];
                if (bounds[16] == 1)
                {
                    if (!float.IsFinite(old)) throw new InvalidDataException("Invalid map bounds.");
                    value = i < 2 ? Math.Min(old, value) : Math.Max(old, value);
                }
                WriteSingleLittleEndian(field, value);
            }
            bounds[16] = 1;
        }

        static void Set(Span<byte> flags, int id)
        {
            int bit = Bit(id);
            flags[bit / 8] |= (byte)(128 >> (bit % 8));
        }
    }
}

public sealed partial class CharacterEditPreview
{
    public IReadOnlyList<MapReveal> Maps { get; }
    public IReadOnlyList<MapReveal> PendingMaps { get; }
    public bool RequiresWorldExport => PendingMaps.Count + PendingGraces.Count > 0;

    public CharacterEditPreview WithMaps(IEnumerable<int> ids)
    {
        var wanted = ids.ToHashSet();
        if (wanted.Except(Maps.Select(m => m.Id)).Any()) throw new InvalidDataException("Unavailable map region.");
        var selected = Maps.Where(m => wanted.Contains(m.Id) && !m.Revealed &&
            (!m.FogOnly || !Maps.Any(p => p.Id == -m.Id && wanted.Contains(p.Id) && !p.Revealed))).ToArray();
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats,
            maps: Array.AsReadOnly(selected));
    }

    internal void WriteMaps(Span<byte> entry, List<(int Start, int Length)> ranges)
    {
        if (PendingMaps.Count == 0) return;
        int menu = MapReveal.Menu(Layout), events = Grace.Events(Layout);
        var data = entry.Slice(menu, 0x1000).ToArray();
        var flags = entry.Slice(events, 4001).ToArray();
        MapReveal.Apply(data, flags, PendingMaps);
        CopyChanges(entry, menu, data);
        CopyChanges(entry, events, flags);

        void CopyChanges(Span<byte> target, int start, byte[] updated)
        {
            for (int i = 0; i < updated.Length; i++)
            {
                if (target[start + i] == updated[i]) continue;
                target[start + i] = updated[i];
                ranges.Add((SaveLayout.Entry(Original.Number) + start + i, 1));
            }
        }
    }

    internal void VerifyMaps(ReadOnlySpan<byte> entry, CharacterLayout layout)
    {
        if (PendingMaps.Count == 0) return;
        var updated = MapReveal.Read(entry, layout, _magic.Expansion);
        if (updated.Count != Maps.Count || PendingMaps.Any(m => !updated.Any(u => u.Id == m.Id && u.Revealed)))
            throw new InvalidDataException("Map reveal did not persist.");
    }
}
