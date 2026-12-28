using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class EquipmentWindow : Window
{
    private sealed record Choice(EquipmentSlot Slot)
    {
        public string Name => Slot.Label();
    }

    private readonly CharacterEditPreview _original;
    private readonly Stack<CharacterEditPreview> _undo = new();
    private bool _updating;
    public CharacterEditPreview Draft { get; private set; }
    private EquipmentDraft Gear => Draft.Equipment;
    private EquipmentPiece? Selected => Pieces.SelectedItem as EquipmentPiece;

    public EquipmentWindow(CharacterEditPreview preview)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        Draft = _original = preview;
        AddGear.IsEnabled = preview.InventoryError == null && Gear.Catalog.Count > 0;
        AddGear.ToolTip = preview.InventoryError ?? "Add a weapon, armor piece or talisman to carried inventory";
        ToolTipService.SetShowOnDisabled(AddGear, true);
        Character.Text = $"Slot {preview.Original.Number:00}  ·  {preview.Original.Character!.Name}";
        View.SelectionChanged += (_, _) =>
        {
            if (View.SelectedIndex == 6) Search.Clear();
            Filter();
        };
        Search.TextChanged += (_, _) => Filter();
        Pieces.SelectionChanged += (_, _) => { if (!_updating) ShowPiece(); };
        Target.SelectionChanged += (_, _) => { if (!_updating) ShowTarget(); };
        Upgrade.SelectionChanged += (_, _) =>
        {
            if (!_updating && Selected is { } item && Upgrade.SelectedIndex >= 0)
                Edit(() => Draft.WithWeaponUpgrade(item.Handle, Upgrade.SelectedIndex));
        };
        Skill.SelectionChanged += (_, _) =>
        {
            if (!_updating && Selected is { } item && Skill.SelectedItem is WeaponSkill skill)
                Edit(() => Draft.WithAshOfWar(item.Handle, skill.Id, skill.DefaultAffinity));
        };
        Affinity.SelectionChanged += (_, _) =>
        {
            if (!_updating && Selected is { } item && Affinity.SelectedItem is string affinity)
                Edit(() => Draft.WithAshOfWar(item.Handle, item.AshId, affinity));
        };
        Filter();
    }

    private void Filter(uint? focus = null)
    {
        var selected = focus ?? Selected?.EditKey;
        string query = Search.Text.Trim();
        var items = Gear.Pieces.Where(p => View.SelectedIndex switch
            {
                0 => p.Slot.HasValue,
                2 => p.Kind == EquipmentKind.Hand,
                3 => p.Kind is EquipmentKind.Head or EquipmentKind.Chest or EquipmentKind.Arms or EquipmentKind.Legs,
                4 => p.Kind is EquipmentKind.Arrow or EquipmentKind.Bolt,
                5 => p.Stored,
                6 => p.Changed,
                7 => p.Kind == EquipmentKind.Talisman,
                _ => true
            })
            .Where(p => query.Length == 0 || $"{p.Name} {p.OriginalName} {p.Location} {p.OriginalLocation} {p.Id} {p.AshName}"
                .Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Slot == null ? p.Stored ? 23 : 22 : (int)p.Slot)
            .ThenBy(p => p.Name).ToArray();
        _updating = true;
        Pieces.ItemsSource = items;
        Pieces.SelectedItem = items.FirstOrDefault(p => p.EditKey == selected) ?? items.FirstOrDefault();
        if (Selected != null) Pieces.ScrollIntoView(Selected);
        _updating = false;
        Count.Text = items.Length == 1 ? "1 ITEM" : $"{items.Length} ITEMS";
        Empty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = query.Length == 0 && View.SelectedIndex == 6 ? "No equipment changes to review."
            : "No matching equipment. Choose All owned gear or change your search.";
        ShowPiece();
        Review.IsEnabled = ResetGear.IsEnabled = Gear.Changes != 0;
        UndoGear.IsEnabled = _undo.Count > 0;
        Apply.IsEnabled = !Gear.Pieces.SequenceEqual(_original.Equipment.Pieces);
        Feedback.SetResourceReference(ForegroundProperty, Gear.Peak > Gear.SavedPeak ? "Warning" : "Muted");
        Feedback.Text = Gear.Changes switch { 0 => "No equipment changes", 1 => "1 item changed", _ => $"{Gear.Changes} items changed" };
        if (Gear.LegendaryCount > Gear.SavedLegendaryCount)
            Feedback.Text += $"   ·   Legendary armaments {Gear.SavedLegendaryCount} → {Gear.LegendaryCount}/9";
        if (Gear.LegendaryTalismanCount > Gear.SavedLegendaryTalismanCount)
            Feedback.Text += $"   ·   Legendary talismans {Gear.SavedLegendaryTalismanCount} → {Gear.LegendaryTalismanCount}/8";
        Feedback.Text += Gear.Peak > Gear.SavedPeak
            ? $"   ·   Matchmaking weapon level {Gear.SavedPeak} → {Gear.Peak}. Lowering upgrades later won’t lower this peak."
            : $"   ·   Matchmaking weapon level {Gear.SavedPeak}";
    }

    private void ShowPiece()
    {
        Details.Visibility = Selected == null ? Visibility.Collapsed : Visibility.Visible;
        if (Selected is not { } item) return;
        _updating = true;
        ItemName.Text = item.Name;
        Location.Text = $"{item.Location}   ·   Position {item.Index}";
        var choices = Gear.CompatibleSlots(item.EditKey).Select(s => new Choice(s)).ToArray();
        TalismanPanel.Visibility = item.Kind == EquipmentKind.Talisman ? Visibility.Visible : Visibility.Collapsed;
        Replace.IsEnabled = item.Quantity == 1 && Draft.InventoryError == null;
        Unequip.Visibility = item.Slot != null ? Visibility.Visible : Visibility.Collapsed;
        EquipPanel.Visibility = choices.Length != 0 ? Visibility.Visible : Visibility.Collapsed;
        Target.ItemsSource = choices;
        Target.SelectedItem = choices.FirstOrDefault(c => c.Slot == item.Slot) ?? choices.FirstOrDefault();
        UpgradePanel.Visibility = item.MaxUpgrade > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpgradeLabel.Text = item.MaxUpgrade == 10 ? "SOMBER UPGRADE" : "STANDARD UPGRADE";
        Upgrade.ItemsSource = Enumerable.Range(0, item.MaxUpgrade + 1).Select(n => $"+{n}").ToArray();
        Upgrade.SelectedIndex = item.Upgrade;
        Max.IsEnabled = item.Upgrade != item.MaxUpgrade;
        var skills = Gear.CompatibleSkills(item.EditKey);
        var current = skills.FirstOrDefault(s => s.Id == item.AshId);
        SkillPanel.Visibility = current == null ? Visibility.Collapsed : Visibility.Visible;
        Skill.ItemsSource = skills;
        Skill.SelectedItem = current;
        Affinity.ItemsSource = current?.Affinities;
        Affinity.SelectedItem = item.Affinity;
        Affinity.IsEnabled = current?.Affinities.Count > 1;
        SkillHint.Text = item.AshId == 0
            ? "Choose a compatible Ash to change affinity."
            : "Original skill clears the Ash and restores Standard.";
        if (item.ReleasesAsh)
            SkillHint.Text += $" {item.SavedAsh} will return to carried inventory.";
        Alter.Visibility = item.Alternate == null ? Visibility.Collapsed : Visibility.Visible;
        Variant.Text = $"Switch to {item.Alternate}";
        Hint.Text = item.Kind switch
        {
            EquipmentKind.Talisman when item.Quantity > 1 => $"Stack of {item.Quantity}. Only single talismans can be replaced.",
            EquipmentKind.Talisman when item.Stored => "Replace this copy in storage or retrieve it in game to equip it.",
            EquipmentKind.Talisman when choices.Length == 0 => "Unequip conflicting talismans before equipping this one.",
            EquipmentKind.Talisman => "Only compatible, unlocked slots are shown. Check HP, FP and stamina in the character review.",
            EquipmentKind.Arrow or EquipmentKind.Bolt => "Slot changes keep the original ammunition count.",
            EquipmentKind.Hand when item.MaxUpgrade == 0 => "This item cannot be upgraded.",
            EquipmentKind.Hand when current == null => "This weapon has a fixed or unsupported skill.",
            EquipmentKind.Hand => "",
            _ => item.Stored ? "Retrieve this item from the chest in game to equip it."
                : "To replace worn armor, select a compatible piece in the Armor view."
        };
        Hint.Visibility = Hint.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _updating = false;
        ShowTarget();
    }

    private void ShowTarget()
    {
        if (Selected is not { } item || Target.SelectedItem is not Choice choice) return;
        var other = Gear.Pieces.FirstOrDefault(p => p.Slot == choice.Slot);
        Equip.IsEnabled = other != item;
        Equip.Content = other != null && item.Slot != null && other != item ? "Swap" : "Equip";
        Destination.Text = other == item ? "Currently equipped here."
            : other == null ? "This slot is empty."
            : $"{other.Name} → {item.Location}";
    }

    private void Edit(Func<CharacterEditPreview> operation, bool adding = false)
    {
        try
        {
            var updated = operation();
            if (!updated.Equipment.Pieces.SequenceEqual(Gear.Pieces)) _undo.Push(Draft);
            Draft = updated;
            if (adding)
            {
                Search.Clear();
                View.SelectedIndex = 1;
            }
            Filter(adding ? Gear.Pieces.Last().EditKey : null);
        }
        catch (InvalidDataException ex)
        {
            ShowPiece();
            Feedback.SetResourceReference(ForegroundProperty, "Warning");
            Feedback.Text = ex.Message;
        }
    }

    private void AddItem(object sender, RoutedEventArgs e)
    {
        var picker = new AddGearWindow(Gear) { Owner = this };
        if (picker.ShowDialog() != true) return;
        if (picker.IncludeMissing && picker.Choice?.Kind == EquipmentKind.Talisman)
            Edit(Draft.WithMissingLegendaryTalismans, adding: true);
        else if (picker.IncludeMissing)
            Edit(Draft.WithMissingLegendaryArmaments, adding: true);
        else if (picker.Choice is { } choice)
            Edit(() => Draft.WithNewEquipment(choice.Id), adding: true);
    }

    private void Undo(object sender, RoutedEventArgs e)
    {
        if (!_undo.TryPop(out var previous)) return;
        Draft = previous;
        Filter();
    }

    private void EquipItem(object sender, RoutedEventArgs e)
    {
        if (Selected is { } item && Target.SelectedItem is Choice target)
            Edit(() => Draft.WithEquipped(item.EditKey, target.Slot));
    }

    private void UnequipTalisman(object sender, RoutedEventArgs e)
    {
        if (Selected is { } item) Edit(() => Draft.WithoutEquippedTalisman(item.EditKey));
    }

    private void ReplaceTalisman(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        var picker = new AddGearWindow(Gear, item) { Owner = this };
        if (picker.ShowDialog() == true && picker.Choice is { } choice)
            Edit(() => Draft.WithTalisman(item.EditKey, choice.Id));
    }

    private void Maximize(object sender, RoutedEventArgs e)
    {
        if (Selected is { } item) Edit(() => Draft.WithWeaponUpgrade(item.Handle, item.MaxUpgrade));
    }

    private void AlterArmor(object sender, RoutedEventArgs e)
    {
        if (Selected is { } item) Edit(() => Draft.WithArmorVariant(item.Handle));
    }

    private void Reset(object sender, RoutedEventArgs e) => Edit(Draft.ResetEquipment);

    private void ShowChanges(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        View.SelectedIndex = 6;
    }

    private void ApplyChanges(object sender, RoutedEventArgs e)
    {
        if (Apply.IsEnabled) DialogResult = true;
    }

    private void HandleKeys(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F || Keyboard.Modifiers != ModifierKeys.Control) return;
        Search.Focus();
        Search.SelectAll();
        e.Handled = true;
    }
}
