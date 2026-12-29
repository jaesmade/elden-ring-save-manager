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
    private readonly DispatcherTimer _resultTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private bool _polling;
    private string? _localFile;
    private bool _loading;

    public MainWindow()
    {
        InitializeComponent();
        Actions.OpenSave.Click += Browse;
        Actions.Reload.Click += Refresh;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        SizeChanged += (_, _) => EditHint.Visibility = ActualHeight < 620 ? Visibility.Collapsed : Visibility.Visible;
        _timer.Tick += async (_, _) => await PollAsync();
        _resultTimer.Tick += (_, _) => ClearResult();
        Profiles.SelectionChanged += (_, _) =>
        {
            CancelSlotDrag();
            ClearResult();
            UpdateMigration();
        };
        _dragScroll.Tick += (_, _) => ScrollDuringDrag(Mouse.GetPosition(RosterScroll));
        Deactivated += (_, _) => CancelSlotDrag();
        Loaded += async (_, _) =>
        {
            _timer.Start();
            await ReloadAsync();
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _resultTimer.Stop();
        };
    }

    private void ClearResult()
    {
        _resultTimer.Stop();
        Result.Visibility = Visibility.Collapsed;
    }

    private void ShowResult(string message)
    {
        _resultTimer.Stop();
        Result.Text = message;
        Result.Visibility = Visibility.Visible;
        _resultTimer.Start();
    }

    private async Task ReloadAsync(bool selectLocal = false, string? steamPath = null)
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
            DataContext = dashboard;
            Profiles.SelectedItem = dashboard.Sources.FirstOrDefault(s => steamPath != null
                ? !s.IsLocal && string.Equals(s.Path, steamPath, StringComparison.OrdinalIgnoreCase)
                : selectLocal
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
            Actions.GameStatus.Text = game switch
            {
                GameState.Closed => "Game closed",
                GameState.Running => "Game running",
                _ => "Game status unknown"
            };
        }
        finally { _polling = false; }
    }

    private async void Refresh(object sender, RoutedEventArgs e) => await ReloadAsync();

    private void UpdateMigration()
    {
        MigrateButton.Visibility = Visibility.Collapsed;
        if (Profiles.SelectedItem is not SaveView selected || DataContext is not Dashboard dashboard) return;
        var choices = dashboard.MigrationChoices(selected);
        if (choices.Length == 0 && !selected.CanMigrateFrom) return;
        MigrateButton.Visibility = Visibility.Visible;
        MigrateButton.Content = choices.Length == 0 ? "Open a v260 save first"
            : selected.CanCopy ? "Migrate from v251…" : "Migrate to v260…";
        MigrateButton.IsEnabled = choices.Length > 0;
        MigrateButton.ToolTip = choices is [var single] ? $"Ctrl+M   ·   {single.Path}" : "Choose a save (Ctrl+M)";
    }

    private async void Migrate(object sender, RoutedEventArgs e)
    {
        if (_loading || Profiles.SelectedItem is not SaveView selected || DataContext is not Dashboard dashboard) return;
        var choices = dashboard.MigrationChoices(selected);
        if (choices.Length == 0) return;
        if (choices is [var only])
        {
            await OpenMigrationAsync(only);
            return;
        }

        var menu = new ContextMenu { PlacementTarget = MigrateButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        foreach (var choice in choices)
        {
            var item = new MenuItem { Header = $"{choice.Title}   ·   {choice.Preview}", ToolTip = choice.Path };
            item.Click += async (_, _) => await OpenMigrationAsync(choice);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;

        Task OpenMigrationAsync(SaveView other) => RunEditAsync(async () =>
        {
            var (source, destination) = selected.CanCopy ? (other, selected) : (selected, other);
            var editor = destination.Editor;
            var preview = await Task.Run(() => editor.PreviewCopy(destination.Sha256!, source.Path));
            if (preview.SourceHash != source.Sha256)
                throw new InvalidDataException("The older save changed. Refresh and try again.");
            return new TransferWindow(editor, preview, null, dashboard.Sources);
        });
    }

    private async void ShowSwap()
    {
        if (_loading || Profiles.SelectedItem is not SaveView { CanSwap: true } view) return;
        await ShowEditAsync(new TransferWindow(view.Editor, view));
    }

    private void SlotAction(object sender, RoutedEventArgs e)
    {
        if (_loading || e.OriginalSource is not Button { DataContext: SlotView slot } button
            || Profiles.SelectedItem is not SaveView { CanCopy: true } view) return;
        if (button.Name != "More")
        {
            RunSlotAction(button.Name, slot, view);
            return;
        }

        var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Add(string label, string action)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => RunSlotAction(action, slot, view);
            menu.Items.Add(item);
        }
        Add("_Copy character…", "Copy");
        Add("_Export character…", "ExportPackage");
        menu.Items.Add(new Separator());
        Add($"_Delete slot {slot.Number}…", "DeletionPreview");
        menu.IsOpen = true;
    }

    private async void RunSlotAction(string action, SlotView slot, SaveView view)
    {
        if (_loading || !ReferenceEquals(Profiles.SelectedItem, view) || view.Sha256 is not { } hash) return;
        var editor = view.Editor;
        int number = slot.Slot.Number;
        switch (action)
        {
            case "CreateCharacter" when slot.Empty:
                var creation = new CreationWindow(number, editor.SteamId) { Owner = this };
                if (creation.ShowDialog() == true && creation.SelectedTemplate is { } template)
                {
                    string name = creation.CharacterName;
                    var looks = creation.Looks;
                    bool revealMap = creation.RevealMap.IsChecked == true;
                    await RunEditAsync(async () => new TransferWindow(editor,
                        await Task.Run(() => editor.PreviewCreation(hash, number, template, name, looks, revealMap))));
                }
                break;
            case "EditCharacter" when !slot.Empty:
                await RunEditAsync(async () => new TransferWindow(editor,
                    await Task.Run(() => editor.PreviewCharacterEdit(hash, number))));
                break;
            case "Copy":
                await RunEditAsync(async () => new TransferWindow(editor,
                    await Task.Run(() => editor.PreviewCopy(hash)), slot, (DataContext as Dashboard)?.Sources));
                break;
            case "DeletionPreview" when !slot.Empty:
                await RunEditAsync(async () => new TransferWindow(editor,
                    await Task.Run(() => editor.PreviewDeletion(hash, number))));
                break;
            case "ExportPackage" when !slot.Empty:
                var dialog = new SaveFileDialog
                {
                    Title = $"Export {slot.Name} from slot {slot.Number}",
                    FileName = $"Character-{slot.Number}.ersmchar",
                    Filter = "ERSM character (*.ersmchar)|*.ersmchar",
                    OverwritePrompt = false
                };
                if (dialog.ShowDialog(this) != true) return;
                string output = dialog.FileName;
                await RunEditAsync(async () =>
                {
                    await Task.Run(() => editor.ExportPackage(hash, number, output));
                    if (IsLoaded) ShowResult($"Exported {slot.Name} to {output}");
                    return null;
                });
                break;
        }
    }

    private async void ImportCharacter(object sender, RoutedEventArgs e)
    {
        if (_loading || Profiles.SelectedItem is not SaveView { CanCopy: true, Sha256: { } hash } view) return;
        var dialog = new OpenFileDialog
        {
            Title = "Import a character from this Steam account",
            Filter = "ERSM character (*.ersmchar)|*.ersmchar"
        };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        var editor = view.Editor;
        await RunEditAsync(async () => new TransferWindow(editor,
            await Task.Run(() => editor.PreviewPackage(path, hash))));
    }

    private async Task RunEditAsync(Func<Task<TransferWindow?>> prepare)
    {
        _loading = true;
        LoadingMessage.Text = "Verifying the selected save…";
        Loading.Visibility = Visibility.Visible;
        Actions.IsEnabled = Profiles.IsEnabled = false;
        TransferWindow? dialog;
        try { dialog = await prepare(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            if (IsLoaded) MessageBox.Show(this, ex.Message, "Cannot process character", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        finally
        {
            Loading.Visibility = Visibility.Collapsed;
            Actions.IsEnabled = Profiles.IsEnabled = true;
            _loading = false;
        }
        if (!IsLoaded || dialog == null) return;
        await ShowEditAsync(dialog);
    }

    private async Task ShowEditAsync(TransferWindow dialog)
    {
        dialog.Owner = this;
        dialog.ShowDialog();
        Actions.Sync();
        if (dialog.RefreshRequired && IsLoaded) await ReloadAsync(steamPath: dialog.DestinationPath);
        if (IsLoaded && dialog.ResultMessage is string message) ShowResult(message);
    }

    private async void Browse(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var dialog = new OpenFileDialog
        {
            Title = "Open a local Elden Ring save",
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
        else if (e.Key == Key.M && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            Migrate(this, e);
        }
        else if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            Browse(this, e);
        }
        else if (e.Key == Key.S && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            e.Handled = true;
            if (!e.IsRepeat) ShowSwap();
        }
        else base.OnKeyDown(e);
    }
}
