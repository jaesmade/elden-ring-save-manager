using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly Dictionary<ulong, BackupMonitor> _monitors = [];
    private bool _polling;
    private string? _localFile;
    private bool _loading;

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _timer.Tick += async (_, _) => await PollAsync();
        Profiles.SelectionChanged += (_, _) =>
        {
            CancelSlotDrag();
            UpdateBackupStatus();
        };
        _dragScroll.Tick += (_, _) => ScrollDuringDrag(Mouse.GetPosition(RosterScroll));
        Deactivated += (_, _) => CancelSlotDrag();
        Loaded += async (_, _) =>
        {
            _timer.Start();
            await ReloadAsync();
        };
        Closed += (_, _) => _timer.Stop();
    }

    private async Task ReloadAsync(bool selectLocal = false)
    {
        if (_loading) return;
        CancelSlotDrag();
        _loading = true;
        Actions.IsEnabled = Profiles.IsEnabled = false;
        LoadingMessage.Text = "Reading saves…";
        Loading.Visibility = Visibility.Visible;
        try
        {
            var previous = Profiles.SelectedItem as SaveView;
            var dashboard = await Task.Run(() => Dashboard.Load(_localFile));
            foreach (var source in dashboard.Sources)
                if (source.FolderId is ulong id && !_monitors.ContainsKey(id))
                    _monitors.Add(id, new BackupMonitor(new BackupStore(new SteamProfile(id, source.Path))));
            DataContext = dashboard;
            Profiles.SelectedItem = dashboard.Sources.FirstOrDefault(s => selectLocal
                ? s.IsLocal
                : s.FolderId == previous?.FolderId && s.Path == previous?.Path)
                ?? dashboard.Sources.MaxBy(s => s.Modified);
            _ = PollAsync();
        }
        finally
        {
            Loading.Visibility = Visibility.Collapsed;
            Actions.IsEnabled = Profiles.IsEnabled = true;
            _loading = false;
        }
    }

    private async Task PollAsync()
    {
        if (_polling) return;
        _polling = true;
        try
        {
            var game = await Task.Run(GameProcess.Check);
            GameStatus.Text = game switch
            {
                GameState.Closed => "Game closed",
                GameState.Running => "Game running",
                _ => "Game status unknown"
            };
            await Task.WhenAll(_monitors.Values.Select(m => Task.Run(() => m.Poll(game))));
            UpdateBackupStatus();
        }
        finally { _polling = false; }
    }

    private void UpdateBackupStatus()
    {
        if (Profiles.SelectedItem is SaveView { FolderId: ulong id } && _monitors.TryGetValue(id, out var monitor))
        {
            var status = monitor.Status;
            BackupInfo.Text = monitor.Recovery != RecoveryState.None ? "Review recovery in Backups"
                : status.Error != null ? "Check backups  ·  Retry"
                : status.Settings.Enabled ? $"Auto every {status.Settings.Minutes} min" : "Auto backups off";
            if (status.LastBackupUtc is DateTime time) BackupInfo.Text += $"\nLatest   {time.ToLocalTime():g}";
            BackupInfo.ToolTip = status.Error;
        }
        else BackupInfo.Text = "";
    }

    private async void Refresh(object sender, RoutedEventArgs e) => await ReloadAsync();

    private void BackUp(object sender, RoutedEventArgs e) => OpenHistory(capture: true);

    private void ShowBackups(object sender, RoutedEventArgs e) => OpenHistory(capture: false);

    private void ShowSwap(object sender, RoutedEventArgs e)
    {
        if (_loading || Profiles.SelectedItem is not SaveView { FolderId: ulong id, CanSwap: true } view) return;
        new TransferWindow(_monitors[id].Store, view) { Owner = this }.ShowDialog();
    }

    private async void SlotAction(object sender, RoutedEventArgs e)
    {
        if (_loading || e.OriginalSource is not Button { DataContext: SlotView slot } button
            || Profiles.SelectedItem is not SaveView { Roster: { } roster, Sha256: not null } view) return;
        if (button.Name is "Copy" or "DeletionPreview" && view.CanCopy && view.FolderId is ulong id)
        {
            await OpenSlotPreviewAsync(_monitors[id].Store, view.Sha256, slot, button.Name == "DeletionPreview");
            return;
        }
        if (button.Name != "Checkpoint" || slot.Empty) return;
        var store = new BackupStore(new SteamProfile(roster.SteamId, view.Path));
        var dialog = new CheckpointWindow(store, view, slot.Slot.Number) { Owner = this };
        dialog.ShowDialog();
        if (dialog.Saved != null) await OpenLibraryAsync(dialog.Saved.Id);
    }

    private async Task OpenSlotPreviewAsync(BackupStore store, string hash, SlotView slot, bool deletion)
    {
        _loading = true;
        LoadingMessage.Text = "Verifying the selected save…";
        Loading.Visibility = Visibility.Visible;
        Actions.IsEnabled = Profiles.IsEnabled = false;
        TransferWindow dialog;
        try
        {
            dialog = deletion
                ? new TransferWindow(store, await Task.Run(() => store.PreviewDeletion(hash, slot.Slot.Number)))
                : new TransferWindow(store, await Task.Run(() => store.PreviewCopy(hash)), slot);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            if (IsLoaded) MessageBox.Show(this, ex.Message, "Cannot preview character", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        finally
        {
            Loading.Visibility = Visibility.Collapsed;
            Actions.IsEnabled = Profiles.IsEnabled = true;
            _loading = false;
        }
        if (!IsLoaded) return;
        dialog.Owner = this;
        dialog.ShowDialog();
    }

    private async void ShowLibrary(object sender, RoutedEventArgs e) => await OpenLibraryAsync();

    private async Task OpenLibraryAsync(Guid? selected = null)
    {
        if (_loading) return;
        _loading = true;
        LoadingMessage.Text = "Verifying checkpoints…";
        var destination = Profiles.SelectedItem is SaveView { FolderId: ulong id, Roster: not null }
            ? _monitors[id].Store : null;
        try
        {
            while (IsLoaded)
            {
                Loading.Visibility = Visibility.Visible;
                IsEnabled = false;
                var library = await Task.Run(() => CharacterLibrary.Load(
                    SteamProfile.WithHistory().Select(profile => new BackupStore(profile))));
                IsEnabled = true;
                Loading.Visibility = Visibility.Collapsed;
                if (!IsLoaded) return;
                var window = new LibraryWindow(library, selected, destination) { Owner = this };
                window.ShowDialog();
                if (window.Exported == null) break;
                selected = window.Exported;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Cannot open character library", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        finally
        {
            IsEnabled = true;
            Loading.Visibility = Visibility.Collapsed;
            _loading = false;
        }
    }

    private void OpenHistory(bool capture)
    {
        if (_loading || Profiles.SelectedItem is not SaveView { FolderId: ulong id }) return;
        new BackupsWindow(_monitors[id], capture) { Owner = this }.ShowDialog();
        UpdateBackupStatus();
    }

    private async void Browse(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var dialog = new OpenFileDialog
        {
            Title = "Inspect a local Elden Ring save",
            Filter = "Elden Ring saves (*.sl2, *.bak)|*.sl2;*.bak|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;
        _localFile = dialog.FileName;
        await ReloadAsync(selectLocal: true);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            Refresh(this, e);
        }
        else if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            Browse(this, e);
        }
        else base.OnKeyDown(e);
    }
}
