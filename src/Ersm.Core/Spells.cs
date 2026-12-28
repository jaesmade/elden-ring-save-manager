using System.Numerics;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Names, IDs and MagicParam slotLength from the vanilla and expansion tables:
// https://github.com/oisis/EldenRing-SaveForge/blob/main/backend/db/data/spell_memory_slots_generated.go
public sealed record Spell(int Id, int Cost, string Kind, string Name)
{
    private static readonly int[] Legendary = [4200, 4210, 4220, 4361, 6110, 6720, 7090];
    internal int Bit => Array.IndexOf(Legendary, Id) is var index && index >= 0 ? 1 << index : 0;
    public bool IsLegendary => Bit != 0;
    public bool Expansion => Id >= 2000000;
    internal static readonly Dictionary<int, Spell> All = Load().ToDictionary(s => s.Id);
    internal static readonly InventoryItem[] Goods = All.Values.Select(s =>
        new InventoryItem(s.Id, s.Name, s.Kind, 1, 0, false)).ToArray();

    private static IEnumerable<Spell> Load()
    {
        using var reader = new StreamReader(typeof(Spell).Assembly.GetManifestResourceStream("Ersm.Core.Spells.txt")!);
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('|');
            yield return new(int.Parse(parts[0]), int.Parse(parts[1]), parts[2], parts[3]);
        }
    }
}

// https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#equippedspells-0x74
internal sealed record SpellState(IReadOnlyList<Spell> Original, int Active, int Capacity, bool Expansion,
    byte Trophy, string? Error)
{
    internal const int Offset = 0x93B4;
    internal static uint Checksum(ReadOnlySpan<byte> block)
    {
        Span<byte> ids = stackalloc byte[56];
        for (int i = 0; i < 14; i++) block.Slice(i * 8, 4).CopyTo(ids[(i * 4)..]);
        return V260StartingTail.Checksum(ids);
    }

    internal static SpellState Read(ReadOnlySpan<byte> entry, CharacterLayout layout, V260Goods goods)
    {
        var player = entry[layout.PlayerOffset..];
        var block = player[Offset..];
        int capacity = player[0xBD] + 2;
        bool dlc = entry[layout.OwnerOffset + 0x29] == 1;
        byte trophy = entry[layout.HistoryOffset - 0x20];
        var list = new List<Spell>();
        int active = ReadInt32LittleEndian(block[112..]);
        string? error = goods.Error;
        if (capacity > 10 || Checksum(block) != ReadUInt32LittleEndian(entry[(layout.PlayerChecksumsOffset + 40)..]))
            error = "Unrecognized memory count or spell checksum.";
        for (int i = 0; i < 14; i++)
        {
            int id = ReadInt32LittleEndian(block[(8 * i)..]);
            int link = ReadInt32LittleEndian(block[(8 * i + 4)..]);
            if (id == -1 && link == 0) continue;
            if (link != -1 || list.Count != i || !Spell.All.TryGetValue(id, out var spell)
                || list.Contains(spell) || !goods.Inventory.Any(s => s.Item.Id == id && s.Quantity == 1))
            {
                error = "Unknown or inconsistent memorized spells. Re-memorize them in game first.";
                break;
            }
            list.Add(spell);
        }
        if (list.Count == 0 ? active is not (-1 or 0) : active < 0 || active >= list.Count)
            error = "Unrecognized active spell index.";
        return new(list.AsReadOnly(), active, capacity, dlc, trophy, error);
    }
}

public sealed partial class CharacterEditPreview
{
    private readonly SpellState _magic;
    public IReadOnlyList<Spell> Memorized { get; }
    public int ActiveSpell { get; }
    public int MemoryUsed => Memorized.Sum(s => s.Cost);
    public int MemoryCapacity => _magic.Capacity + (Equipment.Pieces.Any(p =>
        p.Kind == EquipmentKind.Talisman && p.Id == 1140 && p.Slot.HasValue) ? 2 : 0);
    public string? SpellError => _magic.Error ?? Equipment.Error;
    private IEnumerable<InventoryStack> SpellRows => Goods.Inventory.Where(s => Spell.All.ContainsKey(s.Item.Id));
    public int SpellChanges => SpellRows.Count(s => s.OriginalQuantity != s.Quantity);
    private bool MemoryChanged => ActiveSpell != _magic.Active || !Memorized.SequenceEqual(_magic.Original);
    public bool SpellsChanged => MemoryChanged || SpellChanges > 0;
    public IReadOnlyList<Spell> SpellCatalog => Goods.Inventory.Concat(Goods.AvailableItems)
        .Where(s => Spell.All.ContainsKey(s.Item.Id)).Select(s => Spell.All[s.Item.Id])
        .Where(s => !s.Expansion || _magic.Expansion || Owns(s.Id)).OrderBy(s => s.Name).ToArray();
    public bool Owns(int id) => SpellRows.Any(s => s.Item.Id == id && s.Quantity == 1);
    public int SpellChange(int id) => SpellRows.Where(s => s.Item.Id == id).Sum(s => s.Quantity - s.OriginalQuantity);
    private byte Trophy => (byte)SpellRows.Where(s => s.OriginalQuantity == 0 && s.Quantity == 1)
        .Aggregate((int)_magic.Trophy, (bits, s) => bits | Spell.All[s.Item.Id].Bit);
    public int SavedLegendarySpellCount => BitOperations.PopCount(_magic.Trophy & 127u);
    public int LegendarySpellCount => BitOperations.PopCount(Trophy & 127u);

    private Spell CheckSpell(int id)
    {
        if (SpellError != null) throw new InvalidDataException(SpellError);
        if (!Spell.All.TryGetValue(id, out var spell) || (spell.Expansion && !_magic.Expansion && !Owns(id)))
            throw new InvalidDataException("Spell unavailable for this character.");
        return spell;
    }

    public CharacterEditPreview WithSpell(int id, bool owned = true)
    {
        var spell = CheckSpell(id);
        if (!owned && Memorized.Contains(spell)) throw new InvalidDataException("Forget this spell before removing it.");
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats, Goods.Set(id, false, owned ? 1 : 0));
    }

    public CharacterEditPreview WithMissingLegendarySpells()
    {
        var draft = this;
        foreach (var spell in Spell.All.Values.Where(s => s.IsLegendary && !Owns(s.Id)))
            draft = draft.WithSpell(spell.Id);
        return draft;
    }

    public CharacterEditPreview WithMemory(IEnumerable<int> ids, int active)
    {
        if (SpellError != null) throw new InvalidDataException(SpellError);
        var list = ids.Select(CheckSpell).ToArray();
        if (list.Any(s => !Owns(s.Id)) || list.Distinct().Count() != list.Length)
            throw new InvalidDataException("Choose distinct spells in carried inventory.");
        if (list.Length == 0) active = _magic.Original.Count == 0 ? _magic.Active : -1;
        else if (active < 0 || active >= list.Length) throw new InvalidDataException("Choose an active spell.");
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats,
            spells: Array.AsReadOnly(list), active: active);
    }

    public CharacterEditPreview ResetSpells()
    {
        if (SpellError != null) throw new InvalidDataException(SpellError);
        var goods = Goods;
        foreach (var row in SpellRows.OrderBy(s => s.OriginalQuantity))
            if (row.OriginalQuantity != row.Quantity) goods = goods.Set(row.Item.Id, false, row.OriginalQuantity);
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats, goods,
            spells: _magic.Original, active: _magic.Active);
    }

    internal void WriteSpells(Span<byte> entry, List<(int Start, int Length)> ranges)
    {
        if (!SpellsChanged) return;
        int start = SaveLayout.Entry(Original.Number);
        if (Trophy != _magic.Trophy)
        {
            entry[Layout.HistoryOffset - 0x20] = Trophy;
            ranges.Add((start + Layout.HistoryOffset - 0x20, 1));
        }
        if (!MemoryChanged) return;
        int offset = Layout.PlayerOffset + SpellState.Offset;
        var block = entry.Slice(offset, 0x74);
        for (int i = 0; i < 14; i++)
        {
            WriteInt32LittleEndian(block[(8 * i)..], i < Memorized.Count ? Memorized[i].Id : -1);
            WriteInt32LittleEndian(block[(8 * i + 4)..], i < Memorized.Count ? -1 : 0);
        }
        WriteInt32LittleEndian(block[112..], ActiveSpell);
        WriteUInt32LittleEndian(entry[(Layout.PlayerChecksumsOffset + 40)..], SpellState.Checksum(block));
        ranges.Add((start + offset, block.Length));
        ranges.Add((start + Layout.PlayerChecksumsOffset + 40, 4));
    }

    internal void VerifySpells(ReadOnlySpan<byte> entry, CharacterLayout layout)
    {
        if (!SpellsChanged) return;
        var result = SpellState.Read(entry, layout, V260Goods.Read(entry, layout));
        if (result.Error != null || result.Trophy != Trophy || result.Active != ActiveSpell
            || !result.Original.SequenceEqual(Memorized))
            throw new InvalidDataException("Saved spells differ from the reviewed selection.");
    }
}
