using System.IO;
using System.Text.Json;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class BackupsWindow : Window
{
    private readonly BackupStore _store;
    private readonly BackupMonitor _monitor;

    public BackupsWindow(BackupMonitor monitor, bool capture)
    {
        InitializeComponent();
        _store = monitor.Store;
        _monitor = monitor;
        Account.Text = $"Steam ID   {_store.SteamId}";
        Loaded += async (_, _) =>
        {
            await LoadAsync(capture);
            var settings = _monitor.Status.Settings;
            Enabled.IsChecked = settings.Enabled;
            Minutes.Text = settings.Minutes.ToString();
            Keep.Text = settings.Keep.ToString();
        };
    }

    private async void Apply(object sender, RoutedEventArgs e)
    {
        int.TryParse(Minutes.Text, out int minutes);
        int.TryParse(Keep.Text, out int keep);
        var settings = new BackupSettings(Enabled.IsChecked == true, minutes, keep);
        Panel.IsEnabled = false;
        try
        {
            await Task.Run(() => _monitor.Configure(settings));
            await LoadAsync(false);
            if (_monitor.Status.Error == null) Status.Text = settings.Enabled ? "Automatic backups active." : "Automatic backups off.";
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status.Text = $"Settings failed. {ex.Message}"; }
        finally { Panel.IsEnabled = true; }
    }

    private async void Retry(object sender, RoutedEventArgs e)
    {
        Panel.IsEnabled = false;
        if (_monitor.Status.Settings.Enabled)
        {
            await Task.Run(() => _monitor.Poll(GameState.Unknown, retry: true));
            await LoadAsync(false);
        }
        else await LoadAsync(true);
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
                    await Task.Run(_monitor.Manual);
                    result = "Backup verified and saved.";
                }
                catch (Exception ex) when (IsStorageError(ex)) { result = $"Backup failed. {ex.Message}"; }
            }
            await Task.Run(() => _monitor.Poll(GameState.Unknown));
            RecoveryNotice.Text = _monitor.Recovery switch
            {
                RecoveryState.Unapplied => "The previous replacement did not run. Review the saved versions.",
                RecoveryState.Applied => "The previous replacement took effect. The outgoing save was retained.",
                RecoveryState.Unexpected => "The current file differs from the recovery record. Review and export before proceeding.",
                _ => ""
            };
            RecoveryNotice.Visibility = string.IsNullOrEmpty(RecoveryNotice.Text) ? Visibility.Collapsed : Visibility.Visible;
            Problem.Text = _monitor.Status.Error ?? "";
            Failure.Visibility = Problem.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            var history = await Task.Run(_store.History);
            History.ItemsSource = history.Entries.Select(e => new HistoryRow(e)).ToList();
            History.SelectedIndex = history.Entries.Count == 0 ? -1 : 0;
            string count = history.Entries.Count == 1 ? "1 backup" : $"{history.Entries.Count} backups";
            Summary.Text = $"{count}   ·   {history.SnapshotBytes / 1048576d:F1} MiB in snapshots"
                + (history.InvalidRecords > 0 ? $"   ·   {history.InvalidRecords} unreadable records" : "");
            Status.Text = result;
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status.Text = $"{result} Cannot load history. {ex.Message}"; }
        finally { Panel.IsEnabled = true; }
    }

    private void SaveCheckpoint(object sender, RoutedEventArgs e)
    {
        if (History.SelectedItem is not HistoryRow { HasCharacters: true } row) return;
        var dialog = new CheckpointWindow(_store, row.Entry) { Owner = this };
        dialog.ShowDialog();
        if (dialog.Saved != null) Status.Text = "Checkpoint saved to the character library.";
    }

    private async void Preview(object sender, RoutedEventArgs e)
    {
        if (History.SelectedItem is not HistoryRow { Verified: true } row) return;
        Panel.IsEnabled = false;
        Status.Text = "Verifying recovery copy…";
        bool export = false;
        try
        {
            var preview = await Task.Run(() => _store.PreviewRecovery(row.Entry.Record));
            Status.Text = "";
            export = new RecoveryWindow(preview) { Owner = this }.ShowDialog() == true;
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status.Text = $"Preview failed. {ex.Message}"; }
        finally { Panel.IsEnabled = true; }
        if (export) Export(sender, e);
    }

    private async void Export(object sender, RoutedEventArgs e)
    {
        if (History.SelectedItem is not HistoryRow { Verified: true } row) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export to a new file outside EldenRing",
            OverwritePrompt = false, // Existing files are always rejected by the store.
            FileName = _store.SaveFileName,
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
        public bool HasCharacters => Entry.Roster?.Slots.Any(s => s.Character != null) == true;
        public string State => Verified ? "Verified" : "Verification failed";
        public string Preview => Entry.Error ?? string.Join("   ·   ", Entry.Roster!.Slots
            .Where(s => s.Character != null).Select(s => $"{s.Number:D2}  {s.Character!.Name}  Lv. {s.Character.Level}")
            .DefaultIfEmpty("No characters"));
    }
}
