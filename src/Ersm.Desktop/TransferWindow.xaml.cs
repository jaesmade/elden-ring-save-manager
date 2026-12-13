using System.IO;
using System.Text.Json;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class TransferWindow : Window
{
    private Action<string>? _export;
    private string _fileLabel = "";
    public bool Exported { get; private set; }

    private TransferWindow()
    {
        InitializeComponent();
        Confirm.Checked += (_, _) => Export.IsEnabled = _export != null && ReplacementConfirmed;
        Replace.Checked += (_, _) => Export.IsEnabled = _export != null && Confirm.IsChecked == true;
        Replace.Unchecked += (_, _) => Export.IsEnabled = false;
        Confirm.Unchecked += (_, _) => Export.IsEnabled = false;
        Closing += (_, e) => e.Cancel = !Panel.IsEnabled;
    }

    private bool ReplacementConfirmed => Replace.Visibility == Visibility.Collapsed || Replace.IsChecked == true;

    public TransferWindow(BackupStore store, SaveView view) : this(store, view,
        view.Roster!.Slots.First(s => s.Character != null).Number, null) { }

    public TransferWindow(BackupStore store, SaveView view, int first, int? second) : this()
    {
        Title = "ERSM  •  Swap slots";
        Heading.Text = "Swap slots on a copy";
        Source.Text = $"{view.Account}   ·   {view.Format}   ·   {view.Timestamp}";
        Source.ToolTip = view.Path;
        FirstPicker.Visibility = Visibility.Visible;
        TargetLabel.Text = "SECOND SLOT";
        Notice.Text = "ERSM backs up the current save and exchanges both slots in a new file. The original stays unchanged. In-game and DLC compatibility are unverified.";
        Confirm.Content = "I reviewed both slots, closed the game and waited for Steam Cloud to finish.";
        FirstSlot.ItemsSource = view.Slots;
        Targets.ItemsSource = view.Slots;
        FirstSlot.SelectedIndex = first - 1;
        Targets.SelectedIndex = (second ?? 0) - 1;
        FirstSlot.SelectionChanged += (_, _) => UpdateSwap(store, view);
        Targets.SelectionChanged += (_, _) => UpdateSwap(store, view);
        UpdateSwap(store, view);
    }

    private void UpdateSwap(BackupStore store, SaveView view)
    {
        _export = null;
        Confirm.IsChecked = Confirm.IsEnabled = false;
        CurrentTitle.Text = IncomingTitle.Text = "AFTER SWAP";
        CurrentName.Text = IncomingName.Text = "—";
        CurrentStats.Text = IncomingStats.Text = Archive.Text = CheckpointLabel.Text = "";
        Status.Text = "Choose two different slots, including at least one character.";
        if (FirstSlot.SelectedItem is not SlotView a || Targets.SelectedItem is not SlotView b
            || a.Number == b.Number || a.Empty && b.Empty) return;
        var swap = new SwapPreview(view.Path, view.Roster!, view.Sha256!, a.Slot.Number, b.Slot.Number);
        CurrentTitle.Text = $"SLOT {a.Number} AFTER SWAP";
        IncomingTitle.Text = $"SLOT {b.Number} AFTER SWAP";
        CurrentName.Text = b.Name;
        IncomingName.Text = a.Name;
        CurrentStats.Text = b.Empty ? "—" : Stats(b);
        IncomingStats.Text = a.Empty ? "—" : Stats(a);
        Archive.Text = $"From slot {b.Number}";
        CheckpointLabel.Text = $"From slot {a.Number}";
        Status.Text = "Both slots will move together. The other eight slots stay unchanged.";
        _fileLabel = $"swap-{a.Number}-{b.Number}";
        _export = path => store.ExportSwap(swap, path, confirmed: true);
        Confirm.IsEnabled = true;
    }

    public TransferWindow(BackupStore store, CharacterPreview preview) : this()
    {
        var incoming = new SlotView(preview.Source.Checkpoint!.Slot);
        Source.Text = $"Steam ID {store.SteamId}   ·   SL2 v{preview.Current.Version}   ·   Checkpoint {preview.Source.CapturedUtc.ToLocalTime():g}";
        Source.ToolTip = preview.Destination;
        IncomingTitle.Text = $"INCOMING CHECKPOINT   ·   SLOT {incoming.Number}";
        CheckpointLabel.Text = preview.Source.Label;
        ConfigureTransfer(incoming, preview.Current, preview.SuggestedSlot,
            (slot, path) => store.ExportCharacter(preview, slot, path, confirmed: true));
    }

    public TransferWindow(BackupStore store, PackagePreview preview) : this()
    {
        Title = "ERSM  •  Import character";
        Heading.Text = "Import a character on a copy";
        Source.Text = $"Steam ID {store.SteamId}   ·   SL2 v{preview.Current.Version}   ·   ERSM package v1";
        Source.ToolTip = preview.Destination;
        var incoming = new SlotView(preview.Incoming);
        IncomingTitle.Text = $"IMPORTED CHARACTER   ·   SLOT {incoming.Number}";
        CheckpointLabel.Text = Path.GetFileName(preview.PackagePath);
        CheckpointLabel.ToolTip = preview.PackagePath;
        ConfigureTransfer(incoming, preview.Current, preview.SuggestedSlot,
            (slot, path) => store.ExportCharacter(preview, slot, path, confirmed: true));
    }

    private void ConfigureTransfer(SlotView incoming, SaveRoster current, int? suggested, Action<int, string> write)
    {
        IncomingName.Text = incoming.Name;
        IncomingStats.Text = Stats(incoming);
        Targets.ItemsSource = current.Slots.Select(s => new SlotView(s));
        Targets.SelectedIndex = (suggested ?? 0) - 1;
        Targets.SelectionChanged += (_, _) => UpdatePreview(write);
        UpdatePreview(write);
    }

    private static string Stats(SlotView slot) => $"Level {slot.Level}   ·   {slot.Playtime}";

    private void UpdatePreview(Action<int, string> write)
    {
        _export = null;
        Confirm.IsChecked = false;
        Confirm.IsEnabled = Targets.SelectedItem != null;
        if (Targets.SelectedItem is not SlotView slot)
        {
            CurrentTitle.Text = "CURRENT SLOT";
            CurrentName.Text = "Choose a slot";
            CurrentStats.Text = Archive.Text = "";
            Status.Text = "All ten slots are occupied. Choose which character to replace in the copy.";
            return;
        }
        CurrentTitle.Text = $"CURRENT SLOT {slot.Number}";
        _fileLabel = $"slot-{slot.Number}";
        _export = path => write(slot.Slot.Number, path);
        CurrentName.Text = slot.Name;
        CurrentStats.Text = slot.Empty ? "—" : Stats(slot);
        Archive.Text = slot.Empty ? "No character to archive" : "Archive in the library before export";
        Status.Text = slot.Empty ? $"Add the character to empty slot {slot.Number} in the copy."
            : $"Replace {slot.Name} in slot {slot.Number} of the copy.";
    }

    private async void CreateCopy(object sender, RoutedEventArgs e)
    {
        if (_export is not { } export || Confirm.IsChecked != true || !ReplacementConfirmed) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export a new save outside EldenRing and the backup store",
            OverwritePrompt = false, // Core requires a new file, even if the name was taken after selection.
            FileName = $"ERSM-{_fileLabel}-{DateTime.Now:yyyyMMdd-HHmmss}.sl2",
            Filter = "Elden Ring save (*.sl2)|*.sl2"
        };
        if (dialog.ShowDialog(this) != true) return;
        Panel.IsEnabled = false;
        Status.Text = "Protecting the current save and verifying the new copy…";
        try
        {
            string path = dialog.FileName;
            await Task.Run(() => export(path));
            Exported = true;
            CopySourcePanel.IsEnabled = Replace.IsEnabled = false;
            FirstSlot.IsEnabled = Targets.IsEnabled = Confirm.IsEnabled = Export.IsEnabled = false;
            Cancel.Content = "Close";
            Status.Text = $"Verified copy saved to {path}";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            Confirm.IsChecked = false;
            Status.Text = $"Export failed. {ex.Message}";
        }
        finally { Panel.IsEnabled = true; }
    }
}
