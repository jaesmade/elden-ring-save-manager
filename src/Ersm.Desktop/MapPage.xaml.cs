using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class MapPage : EditorPage
{
    private sealed record Row(MapReveal Map, bool Selected)
    {
        public string Name => Map.Name;
        public bool Available => !Selected && !Map.Revealed;
        public string Detail => $"{Map.Area} · {(Map.FogOnly ? "Fog only" : "Fragment")} · " +
            (Selected ? "Selected" : Map.Revealed ? "Revealed" : "Available");
    }

    private readonly HashSet<int> _selected;
    internal int ChangeCount => _selected.Count;

    public MapPage(CharacterEditPreview draft)
    {
        InitializeComponent();
        Draft = draft;
        _selected = draft.PendingMaps.Select(m => m.Id).ToHashSet();
        Area.Items.Add("All regions");
        foreach (var area in draft.Maps.Select(m => m.Area).Distinct()) Area.Items.Add(area);
        Area.SelectedIndex = 0;
        Area.SelectionChanged += (_, _) => Refresh();
        Filter.SelectionChanged += (_, _) => Refresh();
        Search.TextChanged += (_, _) => Refresh();
        Catalog.SelectionChanged += (_, _) => Add.IsEnabled = Catalog.SelectedItem is Row { Available: true };
        Queue.SelectionChanged += (_, _) => Remove.IsEnabled = Queue.SelectedItem != null;
        Add.Click += (_, _) =>
        {
            if (Catalog.SelectedItem is Row { Available: true } row) SelectRegion(row.Map.Id);
            Refresh();
        };
        Bulk.Click += (_, _) =>
        {
            foreach (Row row in Catalog.Items)
                if (row.Available) SelectRegion(row.Map.Id);
            Refresh();
        };
        Remove.Click += (_, _) =>
        {
            if (Queue.SelectedItem is Row row) _selected.Remove(row.Map.Id);
            Refresh();
        };
        Reset.Click += (_, _) => { _selected.Clear(); Refresh(); };
        Refresh();
    }

    private void SelectRegion(int id)
    {
        if (id > 0) _selected.Remove(-id);
        _selected.Add(id);
    }

    internal override bool TryStage()
    {
        Draft = Draft.WithMaps(_selected);
        return true;
    }

    private void Refresh()
    {
        var rows = Draft.Maps.Where(m => m.FogOnly == (Filter.SelectedIndex == 1) &&
            (Area.SelectedIndex == 0 || m.Area == Area.SelectedItem as string) &&
            m.Name.Contains(Search.Text.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(m => new Row(m, _selected.Contains(m.Id) || m.FogOnly && _selected.Contains(-m.Id))).ToArray();
        var previous = Catalog.SelectedValue;
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Catalog.ItemsSource = rows;
        Catalog.SelectedValue = previous;
        Catalog.SelectedItem ??= rows.FirstOrDefault();
        Empty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Add.IsEnabled = Catalog.SelectedItem is Row { Available: true };
        Count.Text = $"REGIONS  ·  {rows.Length} shown";
        int available = rows.Count(r => r.Available);
        Bulk.Content = $"Select available ({available})";
        Bulk.IsEnabled = available > 0;
        int index = Queue.SelectedIndex;
        Queue.ItemsSource = Draft.Maps.Where(m => _selected.Contains(m.Id)).Select(m => new Row(m, true)).ToArray();
        Queue.SelectedIndex = Math.Min(Math.Max(0, index), _selected.Count - 1);
        Total.Text = $"TO REVEAL  ·  {_selected.Count}";
        Remove.IsEnabled = Reset.IsEnabled = _selected.Count > 0;
        Apply.IsEnabled = !_selected.SetEquals(Draft.PendingMaps.Select(m => m.Id));
        NotifyDraft();
    }
}
