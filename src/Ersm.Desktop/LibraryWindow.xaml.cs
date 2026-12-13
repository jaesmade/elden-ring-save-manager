using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class LibraryWindow : Window
{
    private readonly CharacterLibrary _library;

    public LibraryWindow(CharacterLibrary library, Guid? selected = null)
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _library = library;
        Accounts.Items.Add("All accounts");
        foreach (ulong account in library.Entries.Select(r => r.SteamId).Distinct().Order())
            Accounts.Items.Add(account);
        Accounts.SelectedIndex = 0;
        Accounts.SelectionChanged += (_, _) => Filter();
        Search.TextChanged += (_, _) => Filter();
        Entries.SelectionChanged += (_, _) => Selection.Content = Entries.SelectedItem;
        Warning.Text = library.Unavailable > 0 ? $"{library.Unavailable} unreadable or unverified records skipped." : "";
        Filter(selected);
    }

    private void Filter(Guid? selected = null)
    {
        Entries.Items.Filter = null;
        var rows = _library.Search(Search.Text, Accounts.SelectedItem as ulong?).Select(r => new Row(r)).ToList();
        Entries.ItemsSource = rows;
        Entries.SelectedItem = rows.FirstOrDefault(r => r.Record.Id == selected) ?? rows.FirstOrDefault();
        if (Entries.SelectedItem != null) Entries.ScrollIntoView(Entries.SelectedItem);
        Selection.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = rows.Count > 0 ? "" : _library.Entries.Count == 0
            ? "No verified checkpoints yet. Choose Save checkpoint on a character or in Backups."
            : "No checkpoints match your search.";
        Compare.IsEnabled = rows.Count > 1;
        Reference.Content = null;
        Reference.Visibility = Visibility.Collapsed;
        Compare.Content = "Compare versions";
        Status.Text = rows.Count == 1 ? "1 verified checkpoint" : $"{rows.Count} verified checkpoints";
    }

    private void ToggleComparison(object sender, RoutedEventArgs e)
    {
        if (Reference.Content is Row first) { Filter(first.Record.Id); return; }
        if (Entries.SelectedItem is not Row row) return;
        Reference.Content = row;
        Reference.Visibility = Visibility.Visible;
        Compare.Content = "End comparison";
        Status.Text = "Select a checkpoint to compare with the one on the left.";
        Entries.Items.Filter = item => ((Row)item).Record.Id != row.Record.Id;
        Entries.SelectedIndex = 0;
        Entries.ScrollIntoView(Entries.SelectedItem);
    }

    private sealed record Row(BackupRecord Record)
    {
        public SlotView Slot { get; } = new(Record.Checkpoint!.Slot);
        public string Title => Record.Label!;
        public string Preview => $"{Slot.Name}   ·   Lv. {Slot.Level}   ·   Slot {Slot.Number}";
        public string Path => $"{Created}   ·   {Account}   ·   {Identity}";
        public string Stats => $"Level {Slot.Level}   ·   {Slot.Playtime}";
        public string Source => $"Slot {Slot.Number}   ·   SL2 v{Record.SaveVersion}";
        public string Created => Record.CapturedUtc.ToLocalTime().ToString("G");
        public string Modified => $"Saved {Record.SourceUtc.ToLocalTime():g}";
        public string Account => $"Steam ID {Record.SteamId}";
        public string Identity => $"ID {Record.Id.ToString("N")[..8]}";
        public string Notes => string.IsNullOrEmpty(Record.Checkpoint!.Notes) ? "—" : Record.Checkpoint.Notes;
    }
}
