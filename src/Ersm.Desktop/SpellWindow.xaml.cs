using System.IO;
using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class SpellWindow : Window
{
    private sealed record Row(Spell Item, string Name, string Detail);
    private readonly CharacterEditPreview _initial;
    private readonly Stack<CharacterEditPreview> _undo = new();
    public CharacterEditPreview Draft { get; private set; }
    private Spell? Selected => (Catalog.SelectedItem as Row)?.Item;

    public SpellWindow(CharacterEditPreview preview)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        Draft = _initial = preview;
        Filter.SelectionChanged += (_, _) => RefreshCatalog();
        Search.TextChanged += (_, _) => RefreshCatalog();
        Catalog.SelectionChanged += (_, _) => Controls();
        Memory.SelectionChanged += (_, _) => Controls();
        Loaded += (_, _) => Search.Focus();
        Refresh();
    }

    private void RefreshCatalog()
    {
        var selected = Selected;
        string query = Search.Text.Trim();
        var rows = new List<Row>();
        foreach (var spell in Draft.SpellCatalog)
        {
            bool owned = Draft.Owns(spell.Id);
            int change = Draft.SpellChange(spell.Id);
            bool include = Filter.SelectedIndex switch
            {
                1 => spell.Kind == "Sorcery",
                2 => spell.Kind == "Incantation",
                3 => spell.IsLegendary,
                4 => owned,
                5 => change != 0,
                _ => true
            };
            if (!include || !($"{spell.Name} {spell.Id}".Contains(query, StringComparison.OrdinalIgnoreCase))) continue;
            string label = change switch { 1 => "Added", -1 => "Removed", _ => owned ? "Owned" : "" };
            string detail = $"{spell.Kind}  ·  {Slots(spell)}  ·  {spell.Id}" +
                (spell.Expansion ? "  ·  DLC" : "") + (spell.IsLegendary ? "  ·  Legendary" : "");
            rows.Add(new(spell, spell.Name + (label.Length > 0 ? $"   ·   {label}" : ""), detail));
        }
        Catalog.ItemsSource = rows;
        Catalog.SelectedItem = rows.FirstOrDefault(row => row.Item == selected) ?? rows.FirstOrDefault();
        if (Catalog.SelectedItem != null) Catalog.ScrollIntoView(Catalog.SelectedItem);
        Count.Text = $"CATALOGUE   ·   {rows.Count}    /    Search by name or ID";
        Controls();
    }

    private static string Slots(Spell spell) => spell.Cost == 1 ? "1 slot" : $"{spell.Cost} slots";

    private void Refresh(int memory = -1)
    {
        Memory.ItemsSource = Draft.Memorized.Select((s, i) =>
            new Row(s, $"{i + 1}.  {s.Name}", Slots(s) + (i == Draft.ActiveSpell ? "   ·   Active" : ""))).ToArray();
        Memory.SelectedIndex = memory >= 0 ? memory : Draft.ActiveSpell;
        if (Memory.SelectedItem != null) Memory.ScrollIntoView(Memory.SelectedItem);
        Capacity.Text = $"MEMORY   ·   {Draft.MemoryUsed} / {Draft.MemoryCapacity} slots";
        int missing = Draft.SpellCatalog.Count(s => s.IsLegendary && !Draft.Owns(s.Id));
        Missing.Content = missing > 0 ? $"Add missing legendary spells ({missing})" : "All legendary spells owned";
        Missing.IsEnabled = missing != 0;
        Reset.IsEnabled = Draft.SpellsChanged;
        Undo.IsEnabled = _undo.Count > 0;
        Apply.IsEnabled = !ReferenceEquals(Draft, _initial);
        Feedback.Text = $"Legendary spells   {Draft.SavedLegendarySpellCount} → {Draft.LegendarySpellCount}/7 recorded" +
            $"     ·     {Draft.SpellChanges} inventory edits     ·     {Draft.Memorized.Count} memorized";
        RefreshCatalog();
    }

    private void Controls()
    {
        int i = Memory.SelectedIndex;
        Up.IsEnabled = i > 0;
        Down.IsEnabled = i >= 0 && i < Draft.Memorized.Count - 1;
        Active.IsEnabled = i >= 0 && i != Draft.ActiveSpell;
        Forget.IsEnabled = i >= 0;
        var spell = Selected;
        bool owned = spell != null && Draft.Owns(spell.Id);
        bool memorized = spell != null && Draft.Memorized.Contains(spell);
        Toggle.Content = owned ? "Remove from bag" : "Add to inventory";
        Toggle.IsEnabled = spell != null && !memorized;
        bool full = spell != null && Draft.MemoryUsed + spell.Cost > Draft.MemoryCapacity;
        Learn.Content = memorized ? "Memorized" : full ? "Not enough slots" : owned ? "Memorize" : "Add and memorize";
        Learn.IsEnabled = spell != null && !memorized && !full;
    }

    private void Edit(Func<CharacterEditPreview> operation, int memory = -1)
    {
        try
        {
            var next = operation();
            _undo.Push(Draft);
            Draft = next;
            Refresh(memory);
        }
        catch (InvalidDataException ex) { Feedback.Text = ex.Message; }
    }

    private void ToggleOwned(object sender, RoutedEventArgs e)
    {
        if (Selected is { } s) Edit(() => Draft.WithSpell(s.Id, !Draft.Owns(s.Id)));
    }

    private void Memorize(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } s) return;
        Edit(() => (Draft.Owns(s.Id) ? Draft : Draft.WithSpell(s.Id))
            .WithMemory(Draft.Memorized.Select(x => x.Id).Append(s.Id), Math.Max(0, Draft.ActiveSpell)), Draft.Memorized.Count);
    }

    private void Move(object sender, RoutedEventArgs e)
    {
        int i = Memory.SelectedIndex, j = i + (sender == Up ? -1 : 1);
        var ids = Draft.Memorized.Select(s => s.Id).ToArray();
        int active = ids[Draft.ActiveSpell];
        (ids[i], ids[j]) = (ids[j], ids[i]);
        Edit(() => Draft.WithMemory(ids, Array.IndexOf(ids, active)), j);
    }

    private void Activate(object sender, RoutedEventArgs e) =>
        Edit(() => Draft.WithMemory(Draft.Memorized.Select(s => s.Id), Memory.SelectedIndex));

    private void Unlearn(object sender, RoutedEventArgs e)
    {
        int i = Memory.SelectedIndex;
        int active = Draft.ActiveSpell;
        var ids = Draft.Memorized.Select(s => s.Id).ToList();
        ids.RemoveAt(i);
        Edit(() => Draft.WithMemory(ids, active == i ? 0 : active > i ? active - 1 : active));
    }

    private void AddMissing(object sender, RoutedEventArgs e) => Edit(Draft.WithMissingLegendarySpells);
    private void ResetAll(object sender, RoutedEventArgs e) => Edit(Draft.ResetSpells);
    private void UndoLast(object sender, RoutedEventArgs e)
    {
        Draft = _undo.Pop();
        Refresh();
    }
    private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
