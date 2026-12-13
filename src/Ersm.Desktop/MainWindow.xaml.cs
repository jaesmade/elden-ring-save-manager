using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private string? _localFile;
    private bool _loading;

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _timer.Tick += (_, _) => UpdateGameStatus();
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
        _loading = true;
        Actions.IsEnabled = Profiles.IsEnabled = false;
        Loading.Visibility = Visibility.Visible;
        try
        {
            UpdateGameStatus();
            var previous = Profiles.SelectedItem as SaveView;
            var dashboard = await Task.Run(() => Dashboard.Load(_localFile));
            DataContext = dashboard;
            Profiles.SelectedItem = dashboard.Sources.FirstOrDefault(s => selectLocal
                ? s.IsLocal
                : s.FolderId == previous?.FolderId && s.Path == previous?.Path)
                ?? dashboard.Sources.MaxBy(s => s.Modified);
        }
        finally
        {
            Loading.Visibility = Visibility.Collapsed;
            Actions.IsEnabled = Profiles.IsEnabled = true;
            _loading = false;
        }
    }

    private void UpdateGameStatus()
    {
        try
        {
            var processes = Process.GetProcessesByName("eldenring");
            foreach (var process in processes) process.Dispose();
            GameStatus.Text = processes.Length == 0 ? "Game closed" : "Game running";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            GameStatus.Text = "Game status unknown";
        }
    }

    private async void Refresh(object sender, RoutedEventArgs e) => await ReloadAsync();

    private void BackUp(object sender, RoutedEventArgs e) => OpenHistory(capture: true);

    private void ShowBackups(object sender, RoutedEventArgs e) => OpenHistory(capture: false);

    private void OpenHistory(bool capture)
    {
        if (_loading || Profiles.SelectedItem is not SaveView { FolderId: ulong id } source) return;
        new BackupsWindow(new SteamProfile(id, source.Path), capture) { Owner = this }.ShowDialog();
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
