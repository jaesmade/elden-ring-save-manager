using System.IO;
using System.Text.Json;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class BackupsWindow : Window
{
    private readonly BackupStore _store;

    public BackupsWindow(SteamProfile profile, bool capture)
    {
        InitializeComponent();
        _store = new BackupStore(profile);
        Account.Text = $"Steam ID   {profile.SteamId}";
        Loaded += async (_, _) => await LoadAsync(capture);
    }

    private async void Capture(object sender, RoutedEventArgs e) => await LoadAsync(true);

    private async Task LoadAsync(bool capture)
    {
        Panel.IsEnabled = false;
        Status.Text = capture ? "Capturing and verifying…" : "Checking snapshots…";
        string result = "";
        try
        {
            if (capture)
            {
                try
                {
                    await Task.Run(() => _store.Capture());
                    result = "Backup verified and saved.";
                }
                catch (Exception ex) when (IsStorageError(ex)) { result = $"Backup failed. {ex.Message}"; }
            }
            var history = await Task.Run(_store.History);
            History.ItemsSource = history.Entries.Select(e => new HistoryRow(e)).ToList();
            History.SelectedIndex = history.Entries.Count == 0 ? -1 : 0;
            Summary.Text = $"{history.Entries.Count} backups   ·   {history.SnapshotBytes / 1048576d:F1} MiB in snapshots"
                + (history.InvalidRecords > 0 ? $"   ·   {history.InvalidRecords} unreadable records" : "");
            Status.Text = result;
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status.Text = $"{result} Cannot load history. {ex.Message}"; }
        finally { Panel.IsEnabled = true; }
    }

    private async void Export(object sender, RoutedEventArgs e)
    {
        if (History.SelectedItem is not HistoryRow { Verified: true } row) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export to a new file outside EldenRing",
            FileName = $"ERSM-{row.Entry.Record.CapturedUtc:yyyyMMdd-HHmmss}Z.sl2",
            Filter = "Elden Ring save (*.sl2)|*.sl2"
        };
        if (dialog.ShowDialog(this) != true) return;
        Panel.IsEnabled = false;
        Status.Text = "Verifying export…";
        try
        {
            await Task.Run(() => _store.Export(row.Entry.Record, dialog.FileName));
            Status.Text = "Exported and verified.";
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status.Text = $"Export failed. {ex.Message}"; }
        finally { Panel.IsEnabled = true; }
    }

    private static bool IsStorageError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;

    private sealed record HistoryRow(BackupEntry Entry)
    {
        public string Title => $"{Entry.Record.CapturedUtc.ToLocalTime():G}   ·   {Entry.Record.Trigger}   ·   v{Entry.Record.SaveVersion}";
        public string Hash => Entry.Record.Sha256;
        public bool Verified => Entry.Roster != null;
        public string State => Verified ? "Verified" : "Verification failed";
        public string Preview => Entry.Error ?? string.Join("   ·   ", Entry.Roster!.Slots
            .Where(s => s.Character != null).Select(s => $"{s.Number:D2}  {s.Character!.Name}  Lv. {s.Character.Level}")
            .DefaultIfEmpty("No characters"));
    }
}
