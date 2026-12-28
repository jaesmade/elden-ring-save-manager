using System.Numerics;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Each reinforcement level is a distinct EquipParamGoods row (base + 0..10).
// https://github.com/oisis/EldenRing-SaveForge/blob/main/backend/db/data/ashes.go
public sealed record SpiritAsh(int Id, string Name)
{
    internal const string Category = "Spirit Ashes";
    private static readonly int[] Legendary = [200000, 207000, 223000, 256000, 257000, 258000];
    public bool Expansion => Id >= 2000000;
    public bool IsLegendary => Bit != 0;
    internal int Bit
    {
        get
        {
            int index = Array.IndexOf(Legendary, Id);
            return index < 0 ? 0 : 1 << (7 + index);
        }
    }

    internal static readonly Dictionary<int, SpiritAsh> All = Load().ToDictionary(s => s.Id);
    internal InventoryItem Item => new(Id, Name, Category, 1, 1, false);
    private static IEnumerable<SpiritAsh> Load()
    {
        using var reader = new StreamReader(typeof(SpiritAsh).Assembly.GetManifestResourceStream("Ersm.Core.Spirits.txt")!);
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('|');
            yield return new(int.Parse(parts[0]), parts[1]);
        }
    }
}

public sealed record SpiritEntry(SpiritAsh Ash, bool Stored, int? OriginalLevel, int? Level, bool Linked)
{
    public bool Changed => OriginalLevel != Level;
}

public sealed partial class CharacterEditPreview
{
    public int SpiritChanges => Goods.Inventory.Count(s => s.IsSpirit && s.Changed);
    public int SavedLegendarySpiritCount => BitOperations.PopCount(Goods.SavedTrophies & 0x1F80u);
    public int LegendarySpiritCount => BitOperations.PopCount(Goods.Trophies & 0x1F80u);
    public IReadOnlyList<SpiritEntry> Spirits => Goods.SpiritRows
        .Where(s => _magic.Expansion || !s.Ash.Expansion || s.OriginalLevel.HasValue).ToArray();

    public IReadOnlyList<SpiritAsh> MissingLegendarySpirits
    {
        get
        {
            var rows = Spirits;
            // Require both bags to be readable. An ambiguous entry must never
            // be treated as a missing summon.
            return rows.Where(s => !s.Stored && s.Ash.IsLegendary && s.Level == null
                && rows.Any(other => other.Stored && other.Ash == s.Ash && other.Level == null))
                .Select(s => s.Ash).ToArray();
        }
    }

    // null removes the copy from the selected bag. Level zero is a real item.
    public CharacterEditPreview WithSpiritAsh(int id, int? level, bool stored = false)
    {
        if (level is < 0 or > 10) throw new InvalidDataException("Choose a Spirit Ash level from +0 to +10.");
        var row = Spirits.SingleOrDefault(s => s.Ash.Id == id && s.Stored == stored)
            ?? throw new InvalidDataException("This Spirit Ash is unavailable or its inventory entry is ambiguous.");
        if (level == row.Level) return this;
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats,
            Goods.Set(id, stored, level.HasValue ? 1 : 0, level ?? 0));
    }

    public CharacterEditPreview WithMissingLegendarySpirits(int level = 0)
    {
        var draft = this;
        foreach (var ash in MissingLegendarySpirits) draft = draft.WithSpiritAsh(ash.Id, level);
        return draft;
    }

    public CharacterEditPreview ResetSpirits()
    {
        var goods = Goods;
        foreach (var row in Spirits.Where(s => s.Changed).OrderBy(s => s.OriginalLevel.HasValue))
            goods = goods.Set(row.Ash.Id, row.Stored, row.OriginalLevel.HasValue ? 1 : 0, row.OriginalLevel ?? 0);
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats, goods);
    }
}

internal sealed partial class V260Goods
{
    internal IEnumerable<SpiritEntry> SpiritRows => _rows.Select(r => r.Stack).Where(s => s.IsSpirit)
        .Select(s => new SpiritEntry(SpiritAsh.All[s.Item.Id], s.Stored,
            s.OriginalQuantity == 0 ? null : s.OriginalLevel, s.Quantity == 0 ? null : s.Level, s.Links != 0));

    // The first seven bits are spells. Spirit Ashes span the next two bytes
    // (bits 7..12). Merge pending acquisitions once so neither edit clobbers the other.
    internal ushort SavedTrophies => _state?.Trophies ?? 0;
    internal ushort Trophies
    {
        get
        {
            int bits = SavedTrophies;
            foreach (var s in Inventory)
            {
                if (s.OriginalQuantity != 0 || s.Quantity == 0) continue;
                if (s.IsSpirit) bits |= SpiritAsh.All[s.Item.Id].Bit;
                else if (Spell.All.TryGetValue(s.Item.Id, out var spell)) bits |= spell.Bit;
            }
            return (ushort)bits;
        }
    }

    private static void ReadSpirits(ReadOnlySpan<byte> entry, CharacterLayout layout, Bag bag, bool stored,
        Dictionary<uint, int> indices, HashSet<uint> handles, HashSet<uint> references, List<Row> rows)
    {
        var found = new Dictionary<int, (int Index, int Level)>();
        foreach (var (handle, index) in indices)
        {
            int id = (int)(handle & 0x0FFFFFFF);
            int key = id / 1000 * 1000;
            if (!SpiritAsh.All.ContainsKey(key)) continue;
            int level = id - key;
            if (level > 10 || !found.TryAdd(key, (index, level))) found[key] = (-1, 0);
        }
        var linked = new HashSet<int>();
        foreach (uint handle in handles)
            if (handle >> 28 == 11) linked.Add((int)(handle & 0x0FFFFFFF) / 1000 * 1000);
        foreach (var ash in SpiritAsh.All.Values)
        {
            if (!found.TryGetValue(ash.Id, out var item))
            {
                if (!linked.Contains(ash.Id)) rows.Add(new(new(ash.Item, stored, 0, 0, true), -1));
                continue;
            }
            if (item.Index < 0 || ReadUInt32LittleEndian(entry[(bag.Record(item.Index) + 4)..]) != 1) continue;
            int position = bag.Keys + item.Index;
            int links = 0;
            if (!stored && (linked.Contains(ash.Id) || references.Contains((uint)position)))
            {
                links = ReadLinks(entry, layout, ash.Id + item.Level, position);
                if (links <= 0) continue;
            }
            rows.Add(new(new InventoryStack(ash.Item, stored, 1, 1, links == 0)
                { OriginalLevel = item.Level, Level = item.Level, Links = links }, item.Index));
        }
    }

    private static int Shortcut(int i) => 0x9428 + i * 8 + (i >= 10 ? 4 : 0);

    private static int ReadLinks(ReadOnlySpan<byte> entry, CharacterLayout layout, int id, int index)
    {
        var player = entry[layout.PlayerOffset..];
        var ids = entry[(layout.EquippedIdsOffset + 0x58)..];
        if (ShortcutChecksum(ids) != ReadUInt32LittleEndian(entry[(layout.PlayerChecksumsOffset + 36)..])) return -1;
        for (int i = 0; i < 22; i++)
            if (ReadInt32LittleEndian(player[(0x280 + 4 * i)..]) == index) return -1;
        int mask = 0;
        for (int i = 0; i < 16; i++)
        {
            int offset = Shortcut(i);
            uint handle = ReadUInt32LittleEndian(player[offset..]);
            int position = ReadInt32LittleEndian(player[(offset + 4)..]);
            uint tagged = ReadUInt32LittleEndian(ids[(4 * i)..]);
            if (position != index && (handle & 0x0FFFFFFF) / 1000 != id / 1000 &&
                (tagged & 0x0FFFFFFF) / 1000 != id / 1000) continue;
            if (position != index || handle != (GoodsHandle | (uint)id) || tagged != (0x40000000u | (uint)id)) return -1;
            mask |= 1 << i;
        }
        return mask;
    }

    private static uint ShortcutChecksum(ReadOnlySpan<byte> ids)
    {
        Span<byte> plain = stackalloc byte[64];
        for (int i = 0; i < 64; i += 4)
        {
            uint id = ReadUInt32LittleEndian(ids[i..]);
            WriteUInt32LittleEndian(plain[i..], id >> 28 == 4 && id != 0x4FFFFFFF ? id & 0x0FFFFFFF : uint.MaxValue);
        }
        return V260StartingTail.Checksum(plain);
    }

    private void WriteSpiritLinks(Span<byte> entry, CharacterLayout layout, int start, List<(int Start, int Length)> ranges)
    {
        bool changed = false;
        foreach (var s in Inventory.Where(s => s.Links != 0 && s.Changed))
        {
            for (int i = 0; i < 16; i++)
            {
                if ((s.Links & (1 << i)) == 0) continue;
                int handle = layout.PlayerOffset + Shortcut(i);
                int tagged = layout.EquippedIdsOffset + 0x58 + 4 * i;
                WriteUInt32LittleEndian(entry[handle..], GoodsHandle | s.GoodsId);
                WriteUInt32LittleEndian(entry[tagged..], s.HistoryId);
                ranges.Add((start + handle, 4));
                ranges.Add((start + tagged, 4));
                changed = true;
            }
        }
        if (!changed) return;
        int check = layout.PlayerChecksumsOffset + 36;
        WriteUInt32LittleEndian(entry[check..], ShortcutChecksum(entry[(layout.EquippedIdsOffset + 0x58)..]));
        ranges.Add((start + check, 4));
    }
}
