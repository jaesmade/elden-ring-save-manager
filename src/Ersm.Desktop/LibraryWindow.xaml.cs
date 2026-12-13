using System.IO;
using System.Text.Json;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class LibraryWindow : Window
{
    private readonly CharacterLibrary _library;
    private readonly BackupStore? _destination;
    public Guid? Exported { get; private set; }

    public LibraryWindow(CharacterLibrary library, Guid? selected = null, BackupStore? destination = null)
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _library = library;
        _destination = destination;
        Accounts.Items.Add("All accounts");
        foreach (ulong account in library.Entries.Select(r => r.SteamId).Distinct().Order())
            Accounts.Items.Add(account);
        Accounts.SelectedIndex = 0;
        Accounts.SelectionChanged += (_, _) => Filter();
        Search.TextChanged += (_, _) => Filter();
        Entries.SelectionChanged += (_, _) => UpdateSelection();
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
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        Selection.Content = Entries.SelectedItem;
        Transfer.IsEnabled = false;
        ImportPackage.IsEnabled = _destination != null && Reference.Content == null;
        ExportPackage.IsEnabled = Reference.Content == null && Entries.SelectedItem is Row { Record.SaveVersion: 260 };
        if (Reference.Content != null) return;
        string count = Entries.Items.Count == 1 ? "1 verified checkpoint" : $"{Entries.Items.Count} verified checkpoints";
        if (Entries.SelectedItem is not Row row) { Status.Text = count; return; }
        if (_destination?.SteamId != row.Record.SteamId)
            Status.Text = $"To create a copy, select Steam account {row.Record.SteamId} on the dashboard.";
        else if (row.Record.SaveVersion != 260)
            Status.Text = "Only version 260 checkpoints support character copies.";
        else
        {
            Transfer.IsEnabled = true;
            Status.Text = $"{count}   ·   Copy from Steam account {_destination.SteamId}";
        }
    }

    private const string PackageFilter = "ERSM character (*.ersmchar)|*.ersmchar";

    private async void SavePackage(object sender, RoutedEventArgs e)
    {
        if (Entries.SelectedItem is not Row row) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export one character including its Steam ID",
            Filter = PackageFilter, OverwritePrompt = false,
            FileName = $"ERSM-slot-{row.Slot.Number}-{row.Record.CapturedUtc:yyyyMMdd-HHmmss}Z.ersmchar"
        };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        IsEnabled = false;
        Status.Text = "Verifying and exporting the character…";
        try
        {
            await Task.Run(() =>
            {
                var store = _destination;
                if (store?.SteamId != row.Record.SteamId)
                {
                    var profile = SteamProfile.WithHistory().FirstOrDefault(p => p.SteamId == row.Record.SteamId)
                        ?? throw new InvalidDataException("Reopen the library to refresh this account.");
                    store = new BackupStore(profile);
                }
                store.ExportPackage(row.Record, path);
            });
            Status.Text = $"Character exported to {path}";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = $"Cannot export character. {ex.Message}";
        }
        finally { IsEnabled = true; }
    }

    private async void OpenPackage(object sender, RoutedEventArgs e)
    {
        if (_destination == null) return;
        var dialog = new OpenFileDialog { Title = "Import an ERSM character", Filter = PackageFilter };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        await PreviewAsync(async () => new TransferWindow(_destination,
            await Task.Run(() => _destination.PreviewPackage(path))), Guid.Empty);
    }

    private async void PreviewTransfer(object sender, RoutedEventArgs e)
    {
        if (_destination == null || Entries.SelectedItem is not Row row) return;
        await PreviewAsync(async () => new TransferWindow(_destination,
            await Task.Run(() => _destination.PreviewCharacter(row.Record))), row.Record.Id);
    }

    private async Task PreviewAsync(Func<Task<TransferWindow>> load, Guid selection)
    {
        IsEnabled = false;
        Status.Text = "Verifying the character and current Steam save…";
        try
        {
            var dialog = await load();
            if (!IsLoaded) return;
            IsEnabled = true;
            UpdateSelection();
            dialog.Owner = this;
            dialog.ShowDialog();
            if (dialog.Exported)
            {
                Exported = selection;
                Close();
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = $"Cannot preview character. {ex.Message}";
        }
        finally { IsEnabled = true; }
    }

    private void ToggleComparison(object sender, RoutedEventArgs e)
    {
        if (Reference.Content is Row first) { Filter(first.Record.Id); return; }
        if (Entries.SelectedItem is not Row row) return;
        Reference.Content = row;
        Transfer.IsEnabled = false;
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
