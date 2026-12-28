using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class GraceWindow : Window
{
    private sealed record Row(Grace Site, bool Selected)
    {
        public string Name => Site.Name;
        public bool Available => !Selected && !Site.Unlocked && Site.Blocked == null;
        private string Status => Selected ? "Selected" : Site.Unlocked ? "Unlocked" : Site.Blocked ?? "Available";
        public string Detail => $"{Site.Area}{(Site.Expansion ? " · DLC" : "")}   ·   {Site.Id}   ·   {Status}";
    }

    private readonly HashSet<int> _selected;
    public CharacterEditPreview Draft { get; private set; }

    public GraceWindow(CharacterEditPreview draft)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        Draft = draft;
        _selected = draft.PendingGraces.Select(g => g.Id).ToHashSet();
        Area.Items.Add("All regions");
        Area.Items.Add("Base game");
        if (draft.Graces.Any(g => g.Expansion)) Area.Items.Add("Shadow of the Erdtree");
        foreach (var region in draft.Graces.Select(g => g.Area).Distinct().Order()) Area.Items.Add(region);
        Area.SelectedIndex = 0;
        Area.SelectionChanged += (_, _) => Refresh();
        Filter.SelectionChanged += (_, _) => Refresh();
        Search.TextChanged += (_, _) => Refresh();
        Catalog.SelectionChanged += (_, _) => Add.IsEnabled = Catalog.SelectedItem is Row { Available: true };
        Queue.SelectionChanged += (_, _) => Remove.IsEnabled = Queue.SelectedItem != null;
        Add.Click += (_, _) =>
        {
            if (Catalog.SelectedItem is not Row { Available: true } row) return;
            _selected.Add(row.Site.Id);
            Refresh();
        };
        Bulk.Click += (_, _) =>
        {
            foreach (Row row in Catalog.Items)
                if (row.Available) _selected.Add(row.Site.Id);
            Refresh();
        };
        Remove.Click += (_, _) =>
        {
            if (Queue.SelectedItem is not Row row) return;
            _selected.Remove(row.Site.Id);
            Refresh();
        };
        Reset.Click += (_, _) => { _selected.Clear(); Refresh(); };
        Apply.Click += (_, _) => { Draft = draft.WithGraces(_selected); DialogResult = true; };
        Loaded += (_, _) => Search.Focus();
        Refresh();
    }

    private void Refresh()
    {
        var previous = (Catalog.SelectedItem as Row)?.Site;
        int index = Queue.SelectedIndex;
        var query = Search.Text.Trim();
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var rows = Draft.Graces.OrderBy(g => g.Area).ThenBy(g => g.Name)
            .Select(g => new Row(g, _selected.Contains(g.Id))).ToArray();
        var shown = rows.Where(r => (Area.SelectedItem as string) switch
        {
            "All regions" => true,
            "Base game" => !r.Site.Expansion,
            "Shadow of the Erdtree" => r.Site.Expansion,
            var area => r.Site.Area == area
        }).Where(r => Filter.SelectedIndex switch
        {
            1 => r.Available,
            2 => r.Site.Unlocked,
            3 => !r.Site.Unlocked && r.Site.Blocked != null,
            _ => true
        }).Where(r => r.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            r.Site.Area.Contains(query, StringComparison.OrdinalIgnoreCase) || r.Site.Id.ToString().Contains(query)).ToArray();
        Catalog.ItemsSource = shown;
        Catalog.SelectedItem = shown.FirstOrDefault(r => r.Site == previous) ?? shown.FirstOrDefault();
        if (Catalog.SelectedItem != null) Catalog.ScrollIntoView(Catalog.SelectedItem);
        Empty.Visibility = shown.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Add.IsEnabled = Catalog.SelectedItem is Row { Available: true };
        Count.Text = $"DESTINATIONS  ·  {shown.Length} shown";
        int available = shown.Count(r => r.Available);
        Bulk.Content = $"Select available ({available})";
        Bulk.IsEnabled = available > 0;
        Queue.ItemsSource = rows.Where(r => r.Selected).ToArray();
        Queue.SelectedIndex = Math.Min(Math.Max(0, index), _selected.Count - 1);
        Total.Text = $"TO UNLOCK  ·  {_selected.Count}";
        Remove.IsEnabled = Reset.IsEnabled = _selected.Count > 0;
        Apply.IsEnabled = !_selected.SetEquals(Draft.PendingGraces.Select(g => g.Id));
    }
}
