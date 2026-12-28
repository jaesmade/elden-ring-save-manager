using System.IO;
using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class SpiritWindow : Window
{
    private sealed record Row(SpiritAsh Ash, SpiritEntry? Held, SpiritEntry? Stored)
    {
        public string Name => Ash.Name;
        public bool Owned => Held?.Level != null || Stored?.Level != null;
        public bool Changed => Held?.Changed == true || Stored?.Changed == true;
        public string Detail => string.Join("   ·   ", new[]
        {
            $"ID {Ash.Id}", Ash.IsLegendary ? "Legendary" : null, Ash.Expansion ? "DLC" : null,
            Label(Held, "Carried"), Label(Stored, "Stored")
        }.Where(s => s != null));

        private static string? Label(SpiritEntry? copy, string bag)
        {
            if (copy == null) return $"{bag} unavailable";
            if (copy.Changed)
                return $"{bag} {Value(copy.OriginalLevel)} → {Value(copy.Level)}";
            return copy.Level == null ? null : $"{bag} +{copy.Level}";
        }
        private static string Value(int? level) => level == null ? "—" : $"+{level}";
    }

    private readonly CharacterEditPreview _initial;
    private readonly Stack<CharacterEditPreview> _undo = new();
    public CharacterEditPreview Draft { get; private set; }
    private Row? Selected => Catalog.SelectedItem as Row;
    private SpiritEntry? Copy => Bag.SelectedIndex == 1 ? Selected?.Stored : Selected?.Held;

    public SpiritWindow(CharacterEditPreview preview)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        Draft = _initial = preview;
        Level.ItemsSource = BatchLevel.ItemsSource = Enumerable.Range(0, 11).Select(i => $"+{i}").ToArray();
        BatchLevel.SelectedIndex = 0;
        Search.TextChanged += (_, _) => RefreshList();
        Filter.SelectionChanged += (_, _) => RefreshList();
        Catalog.SelectionChanged += (_, _) =>
        {
            if (Selected is not { } row) return;
            Bag.SelectedIndex = row.Held == null || (row.Held.Level == null && row.Stored?.Level != null) ? 1 : 0;
            ShowCopy();
        };
        Bag.SelectionChanged += (_, _) => ShowCopy();
        Level.SelectionChanged += (_, _) => ShowActions();
        Loaded += (_, _) => Search.Focus();
        Refresh();
    }

    private void RefreshList()
    {
        var previous = Selected?.Ash;
        int bag = Bag.SelectedIndex;
        var query = Search.Text.Trim();
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var rows = Draft.Spirits.GroupBy(s => s.Ash)
            .Select(g => new Row(g.Key, g.FirstOrDefault(s => !s.Stored), g.FirstOrDefault(s => s.Stored)))
            .Where(row => Filter.SelectedIndex switch
            {
                1 => row.Ash.IsLegendary,
                2 => row.Owned,
                3 => !row.Owned && row.Held != null && row.Stored != null,
                4 => row.Ash.Expansion,
                5 => row.Changed,
                _ => true
            })
            .Where(row => row.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || row.Ash.Id.ToString().Contains(query))
            .OrderBy(row => row.Name).ToArray();
        Catalog.ItemsSource = rows;
        Catalog.SelectedItem = rows.FirstOrDefault(row => row.Ash == previous) ?? rows.FirstOrDefault();
        if (Selected != null)
        {
            if (Selected.Ash == previous) Bag.SelectedIndex = bag;
            Catalog.ScrollIntoView(Selected);
        }
        Empty.Visibility = Selected == null ? Visibility.Visible : Visibility.Collapsed;
        Details.Visibility = Selected == null ? Visibility.Collapsed : Visibility.Visible;
        Count.Text = $"{rows.Length} shown";
        ShowCopy();
    }

    private void ShowCopy()
    {
        if (Selected is not { } row) return;
        ItemName.Text = row.Name;
        Info.Text = (row.Ash.Expansion ? "Shadow of the Erdtree" : "Base game") +
            (row.Ash.IsLegendary ? "   ·   Legendary" : "") +
            (Copy?.Level is int n ? $"   ·   Current +{n}" : "");
        Level.SelectedIndex = Copy?.Level ?? 0;
        Hint.Text = Copy switch
        {
            null => "This copy could not be verified.",
            { Linked: true } => "Linked to a quick item or pouch. Level changes preserve the link. Unequip in game to remove.",
            _ => "No runes or Glovewort are spent."
        };
        ShowActions();
    }

    private void ShowActions()
    {
        var copy = Copy;
        Level.IsEnabled = copy != null;
        Max.IsEnabled = copy != null && Level.SelectedIndex < 10;
        Set.Content = copy?.Level == null ? "Add copy" : "Set level";
        Set.IsEnabled = copy != null && Level.SelectedIndex >= 0 && copy.Level != Level.SelectedIndex;
        Remove.IsEnabled = copy is { Level: not null, Linked: false };
    }

    private void Refresh()
    {
        int count = Draft.MissingLegendarySpirits.Count;
        Missing.Content = count == 0 ? "No eligible additions" : $"Add missing ({count})";
        BatchLevel.IsEnabled = Missing.IsEnabled = count > 0;
        Feedback.Text = $"Legendary ashes   {Draft.SavedLegendarySpiritCount} → {Draft.LegendarySpiritCount}/6 recorded" +
            $"     ·     {Draft.SpiritChanges} {(Draft.SpiritChanges == 1 ? "change" : "changes")}";
        Undo.IsEnabled = _undo.Count > 0;
        Reset.IsEnabled = Draft.SpiritChanges > 0;
        Apply.IsEnabled = !_initial.Spirits.SequenceEqual(Draft.Spirits);
        RefreshList();
    }

    private void Edit(Func<CharacterEditPreview> edit)
    {
        try
        {
            var next = edit();
            _undo.Push(Draft);
            Draft = next;
            Refresh();
        }
        catch (InvalidDataException ex) { Feedback.Text = ex.Message; }
    }

    private void SetLevel(object sender, RoutedEventArgs e)
    {
        if (Copy is { } copy) Edit(() => Draft.WithSpiritAsh(copy.Ash.Id, Level.SelectedIndex, copy.Stored));
    }

    private void RemoveCopy(object sender, RoutedEventArgs e)
    {
        if (Copy is { } copy) Edit(() => Draft.WithSpiritAsh(copy.Ash.Id, null, copy.Stored));
    }

    private void AddMissing(object sender, RoutedEventArgs e) =>
        Edit(() => Draft.WithMissingLegendarySpirits(BatchLevel.SelectedIndex));

    private void Maximize(object sender, RoutedEventArgs e) => Level.SelectedIndex = 10;
    private void ResetAll(object sender, RoutedEventArgs e) => Edit(Draft.ResetSpirits);
    private void UndoLast(object sender, RoutedEventArgs e)
    {
        Draft = _undo.Pop();
        Refresh();
    }
    private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
