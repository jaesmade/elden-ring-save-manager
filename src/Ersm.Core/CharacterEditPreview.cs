using System.Text;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// Keep the selected slot and source hash fixed while the draft changes.
public sealed partial class CharacterEditPreview
{
    public string Destination { get; }
    public SaveSlot Original { get; }
    public SaveSlot Proposed { get; }
    public RuneBalance? OriginalRunes { get; }
    public RuneBalance? ProposedRunes { get; }
    public CharacterStats? OriginalStats { get; }
    public CharacterStats? ProposedStats { get; }
    public bool StatsChanged => OriginalStats != ProposedStats;
    public bool NameChanged => Original.Character!.Name != Proposed.Character!.Name;
    public bool RunesChanged => OriginalRunes != ProposedRunes;
    public bool HasChanges => NameChanged || RunesChanged || StatsChanged || Goods.Changes > 0 || Equipment.Changes > 0 || SpellsChanged || RequiresWorldExport;
    public EquipmentDraft Equipment { get; }
    internal V260Goods Goods { get; }
    public IReadOnlyList<InventoryStack> Inventory => Goods.Inventory.Where(s => s.Regular).ToArray();
    public IReadOnlyList<InventoryStack> AvailableItems => Goods.AvailableItems.Where(s => s.Regular).ToArray();
    public string? InventoryError => Goods.Error;
    public int InventoryChanges => Goods.Changes - SpellChanges - SpiritChanges;
    internal CharacterStats? RaisedTo => Proposed.Character!.Level > Original.Character!.Level ? ProposedStats : null;
    internal string Before { get; }
    internal ulong Owner { get; }
    internal CharacterLayout Layout { get; }
    internal int NameOffset => Layout.PlayerOffset + 0x94;
    internal const int NameSize = 32;

    internal CharacterEditPreview(SteamProfile profile, string hash, SaveSlot slot, FileStream input)
    {
        if (slot.Character is not { } character)
            throw new InvalidDataException("Choose an occupied slot to edit.");
        Destination = profile.FilePath;
        Owner = profile.SteamId;
        Before = hash;
        Original = Proposed = slot;
        var entry = CharacterCopy.ReadEntry(input, slot);
        Layout = CharacterLayout.Read(entry, Owner, character, 260);
        var name = entry.AsSpan(NameOffset, NameSize);
        Span<byte> summary = stackalloc byte[ProfileSize];
        input.Position = Profile(slot.Number);
        input.ReadExactly(summary);
        if (!name.SequenceEqual(summary[..NameSize]) || !name.StartsWith(Encoding.Unicode.GetBytes(character.Name)))
            throw new InvalidDataException("The saved character names disagree or contain invalid UTF-16.");
        OriginalRunes = ProposedRunes = V260Runes.Read(entry, summary, Layout);
        OriginalStats = ProposedStats = V260Stats.Read(entry, summary, Layout);
        Goods = V260Goods.Read(entry, Layout);
        Equipment = EquipmentDraft.Read(entry, summary, Layout);
        _magic = SpellState.Read(entry, Layout, Goods);
        Graces = Grace.Read(entry, Layout, _magic.Expansion);
        PendingGraces = [];
        Maps = MapReveal.Read(entry, Layout, _magic.Expansion);
        PendingMaps = [];
        Memorized = _magic.Original;
        ActiveSpell = _magic.Active;
    }

    private CharacterEditPreview(CharacterEditPreview source, string name, ulong? held, CharacterStats? stats,
        V260Goods? goods = null, EquipmentDraft? equipment = null, IReadOnlyList<Spell>? spells = null, int? active = null,
        IReadOnlyList<Grace>? graces = null, IReadOnlyList<MapReveal>? maps = null)
    {
        Goods = goods ?? source.Goods;
        Equipment = equipment ?? source.Equipment;
        _magic = source._magic;
        Graces = source.Graces;
        Maps = source.Maps;
        PendingMaps = maps ?? source.PendingMaps;
        PendingGraces = graces ?? source.PendingGraces;
        Memorized = spells ?? source.Memorized;
        ActiveSpell = active ?? source.ActiveSpell;
        if (SpellError == null && (spells != null || equipment != null) && MemoryUsed > MemoryCapacity)
            throw new InvalidDataException("Not enough memory. Forget a spell first.");
        if (goods != null || equipment != null) Goods.CheckCapacity(Equipment);
        Destination = source.Destination;
        Owner = source.Owner;
        Before = source.Before;
        Layout = source.Layout;
        Original = source.Original;
        OriginalStats = source.OriginalStats;
        ProposedStats = stats;
        var character = Original.Character!;
        Proposed = Original with { Character = character with
            { Name = name, Level = stats == null ? character.Level : (uint)stats.Level } };
        OriginalRunes = source.OriginalRunes;
        ProposedRunes = OriginalRunes is { } saved ? saved.Set(held ?? saved.Held, RaisedTo) : null;
    }

    public CharacterEditPreview WithName(string name)
    {
        if (CharacterDraft.NameError(name) is string error) throw new InvalidDataException(error);
        return new(this, name, ProposedRunes?.Held, ProposedStats);
    }

    public CharacterEditPreview WithItemQuantity(int itemId, bool stored, int quantity) =>
        Spell.All.ContainsKey(itemId) ? throw new InvalidDataException("Use the spell editor for magic.") :
        SpiritAsh.All.ContainsKey(itemId) ? throw new InvalidDataException("Use the Spirit Ashes editor for summons.") :
            new(this, Proposed.Character!.Name, ProposedRunes?.Held, ProposedStats, Goods.Set(itemId, stored, quantity));

    private CharacterEditPreview WithEquipment(EquipmentDraft equipment)
    {
        if (SpellError != null) equipment.CheckMemory();
        var stats = ProposedStats;
        var effects = equipment.EquippedEffects();
        if (effects != Equipment.EquippedEffects())
        {
            if (OriginalStats == null || stats == null)
                throw new InvalidDataException("Cannot verify resource bars for this talisman change.");
            stats = OriginalStats.Allocate(stats.Attributes, effects);
        }
        return new(this, Proposed.Character!.Name, ProposedRunes?.Held, stats, equipment: equipment);
    }

    public CharacterEditPreview WithEquipped(uint handle, EquipmentSlot target) =>
        WithEquipment(Equipment.Equip(handle, target));

    public CharacterEditPreview WithWeaponUpgrade(uint handle, int level) =>
        WithEquipment(Equipment.Upgrade(handle, level));

    public CharacterEditPreview WithArmorVariant(uint handle) => WithEquipment(Equipment.Alter(handle));

    public CharacterEditPreview WithNewEquipment(uint catalogId) =>
        WithEquipment(Equipment.Add(catalogId, Goods.GearPosition(Equipment.Pieces.Count(p => p.Added))));

    public CharacterEditPreview WithMissingLegendaryArmaments()
    {
        var draft = this;
        foreach (var option in Equipment.MissingLegendaryArmaments)
            draft = draft.WithNewEquipment(option.Id);
        return draft;
    }

    public CharacterEditPreview WithMissingLegendaryTalismans()
    {
        var draft = this;
        foreach (var option in Equipment.MissingLegendaryTalismans)
            draft = draft.WithNewEquipment(option.Id);
        return draft;
    }

    public CharacterEditPreview WithTalisman(uint key, uint catalogId) =>
        WithEquipment(Equipment.ReplaceTalisman(key, catalogId));

    public CharacterEditPreview WithoutEquippedTalisman(uint key) =>
        WithEquipment(Equipment.UnequipTalisman(key));

    public CharacterEditPreview WithAshOfWar(uint handle, uint ashId, string affinity) =>
        WithEquipment(Equipment.Infuse(handle, ashId, affinity));

    public CharacterEditPreview ResetEquipment() => WithEquipment(Equipment.Reset());

    public CharacterEditPreview WithAttributes(CharacterAttributes attributes)
    {
        if (OriginalStats == null || OriginalRunes == null)
            throw new InvalidDataException("Cannot verify this character's attributes, level or rune data.");
        return new(this, Proposed.Character!.Name, ProposedRunes!.Value.Held,
            OriginalStats.Allocate(attributes, ProposedStats!.Effects));
    }

    public CharacterEditPreview WithLevel(int target)
    {
        if (ProposedStats is not { } stats) throw new InvalidDataException("Cannot verify the character's attributes.");
        return WithAttributes(stats.Attributes.SpreadToLevel(stats.Origin, target));
    }

    // Both modes describe the entire edit relative to the original save.
    public CharacterEditPreview WithHeldRunes(uint balance) => ChangeRunes(balance, add: false);
    public CharacterEditPreview WithAddedRunes(uint amount) => ChangeRunes(amount, add: true);

    private CharacterEditPreview ChangeRunes(uint value, bool add)
    {
        if (OriginalRunes is not { } saved)
            throw new InvalidDataException("Cannot verify this character's rune balance.");
        ulong held = add ? (ulong)saved.Held + value : value;
        return new(this, Proposed.Character!.Name, held, ProposedStats);
    }

    internal void UpdateName(Span<byte> entry, Span<byte> profile)
    {
        if (!NameChanged) return;
        var field = entry.Slice(NameOffset, NameSize);
        field.Clear();
        Encoding.Unicode.GetBytes(Proposed.Character!.Name, field);
        field.CopyTo(profile);
    }
}

public sealed partial class SaveEditor
{
    public CharacterEditPreview PreviewCharacterEdit(string expectedHash, int slot)
    {
        if (slot is < 1 or > SlotCount) throw new InvalidDataException("Choose a slot from 01 to 10.");
        using var input = File.OpenRead(_profile.FilePath);
        var current = ReadCurrent(expectedHash);
        return new(_profile, expectedHash, current.Slots[slot - 1], input);
    }

    public void ExportCharacterEdit(CharacterEditPreview preview, string output, bool confirmed) =>
        WriteCharacterEdit(preview, NewExportPath(output), confirmed, GameProcess.Check);

    public void ApplyCharacterEdit(CharacterEditPreview preview, bool confirmed) =>
        WriteCharacterEdit(preview, null, confirmed, GameProcess.Check);

    internal void WriteCharacterEdit(CharacterEditPreview preview, string? output, bool confirmed,
        Func<GameState> game, Action? staged = null)
    {
        if (output == null && preview.RequiresWorldExport)
            throw new InvalidDataException("World changes require a separate export for offline testing.");
        if (!confirmed || preview.Destination != _profile.FilePath || preview.Owner != SteamId)
            throw new InvalidDataException("Confirm the character edit for the selected save and slot.");
        WriteVerified(preview.Before, output, game, (current, temp) =>
            CharacterCopy.StageCharacterEdit(_profile.FilePath, current, preview, temp), staged);
    }
}
