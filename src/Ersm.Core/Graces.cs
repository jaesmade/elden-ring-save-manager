using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Cross-reference vanilla grace_entities, event_flags, grace_bosses and grace_regions
// from https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data
// Columns: flag, name, area, DLC, packed boss prerequisite bit (0 = none), region IDs.
public sealed record Grace(int Id, string Name, string Area, bool Expansion, bool Unlocked, string? Blocked)
{
    internal int[] Regions { get; init; } = [];
    internal int BossBit { get; init; }
    // eventflag_bst.txt maps groups 71..76 to contiguous storage groups 21..26.
    internal int Bit => Id - 50000;
    internal static readonly Grace[] Catalog = Load().ToArray();

    private static IEnumerable<Grace> Load()
    {
        using var reader = new StreamReader(typeof(Grace).Assembly.GetManifestResourceStream("Ersm.Core.Graces.txt")!);
        while (reader.ReadLine() is { } line)
        {
            var p = line.Split('|');
            yield return new Grace(int.Parse(p[0]), p[1], p[2], p[3] == "1", false, null)
            {
                BossBit = int.Parse(p[4]), Regions = p.Skip(5).Select(int.Parse).ToArray()
            };
        }
    }

    internal static int Events(CharacterLayout l) => l.HistoryOffset + V260StartingHistory.HistorySize + 8 + 0x400 + 0x1D;
    internal static int RegionCount(CharacterLayout l) => l.StorageOffset + V260Inventory.StorageSize + 0x100;
    private static bool Set(ReadOnlySpan<byte> flags, int bit) => (flags[bit / 8] & (128 >> (bit % 8))) != 0;

    internal static IReadOnlyList<Grace> Read(ReadOnlySpan<byte> entry, CharacterLayout layout, bool dlc)
    {
        var flags = entry.Slice(Events(layout), V260StartingEvents.Size);
        var list = new List<Grace>();
        foreach (var site in Catalog)
        {
            if (site.Expansion && !dlc) continue;
            string? reason = site.Area is "Leyndell, Ashen Capital" or "Leyndell, Royal Capital"
                ? "Capital phase unverified" : site.BossBit != 0 && !Set(flags, site.BossBit) ? "Boss undefeated" : null;
            list.Add(site with { Unlocked = Set(flags, site.Bit), Blocked = reason });
        }
        return list.AsReadOnly();
    }
}

public sealed partial class CharacterEditPreview
{
    public IReadOnlyList<Grace> Graces { get; }
    public IReadOnlyList<Grace> PendingGraces { get; }

    public CharacterEditPreview WithGraces(IEnumerable<int> ids)
    {
        var wanted = ids.ToHashSet();
        var selected = Graces.Where(g => wanted.Contains(g.Id)).ToArray();
        if (selected.Length != wanted.Count || selected.Any(g => !g.Unlocked && g.Blocked != null))
            throw new InvalidDataException("Unavailable Site of Grace.");
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats,
            graces: Array.AsReadOnly(selected.Where(g => !g.Unlocked).ToArray()));
    }

    internal void WriteGraces(Span<byte> entry, List<(int Start, int Length)> ranges)
    {
        foreach (var group in PendingGraces.GroupBy(g => g.Bit / 8))
        {
            int offset = Grace.Events(Layout) + group.Key;
            foreach (var site in group) entry[offset] |= (byte)(128 >> (site.Bit % 8));
            ranges.Add((SaveLayout.Entry(Original.Number) + offset, 1));
        }
    }

    // Append after all equipment and refill growth. The range checker realigns
    // the same suffix of the baseline, including every unrelated event flag.
    internal (int Start, int End, int Size)? AddRegions(Span<byte> entry, CharacterLayout layout)
    {
        if (PendingGraces.Count == 0) return null;
        int offset = Grace.RegionCount(layout);
        int count = ReadInt32LittleEndian(entry[offset..]);
        int pos = offset + 4;
        var known = new HashSet<int>();
        for (int i = 0; i < count; i++, pos += 4) known.Add(ReadInt32LittleEndian(entry[pos..]));
        var extra = PendingGraces.SelectMany(g => g.Regions).Where(known.Add).ToArray();
        if (extra.Length == 0) return null;
        int growth = extra.Length * 4;
        if (growth > entry.Length - layout.DataEnd) throw new InvalidDataException("No space for new travel regions.");
        entry[pos..layout.DataEnd].CopyTo(entry[(pos + growth)..]);
        WriteInt32LittleEndian(entry[offset..], count + extra.Length);
        for (int i = 0; i < extra.Length; i++) WriteInt32LittleEndian(entry[(pos + 4 * i)..], extra[i]);
        int start = SaveLayout.Entry(Original.Number);
        return (start + pos, start + layout.DataEnd, growth);
    }

    internal void VerifyGraces(ReadOnlySpan<byte> entry, CharacterLayout layout)
    {
        if (PendingGraces.Count == 0) return;
        var updated = Grace.Read(entry, layout, _magic.Expansion);
        var pending = PendingGraces.Select(g => g.Id).ToHashSet();
        if (!Graces.Select(g => pending.Contains(g.Id) ? g with { Unlocked = true } : g).SequenceEqual(updated))
            throw new InvalidDataException("Grace unlocks differ from the selection.");
        int offset = Grace.RegionCount(layout);
        var regions = new HashSet<int>();
        int count = ReadInt32LittleEndian(entry[offset..]);
        for (int i = 1; i <= count; i++) regions.Add(ReadInt32LittleEndian(entry[(offset + 4 * i)..]));
        if (!PendingGraces.SelectMany(g => g.Regions).All(regions.Contains))
            throw new InvalidDataException("Missing Grace travel region.");
    }
}
