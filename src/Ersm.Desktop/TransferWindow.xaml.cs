using System.IO;
using System.Text.Json;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class TransferWindow : Window
{
    private readonly BackupStore _store;
    private readonly CharacterPreview _preview;
    public bool Exported { get; private set; }

    public TransferWindow(BackupStore store, CharacterPreview preview)
    {
        InitializeComponent();
        _store = store;
        _preview = preview;
        var incoming = new SlotView(preview.Source.Checkpoint!.Slot);
        Source.Text = $"Steam ID {store.SteamId}   ·   SL2 v{preview.Current.Version}   ·   Checkpoint {preview.Source.CapturedUtc.ToLocalTime():g}";
        Source.ToolTip = preview.Destination;
        IncomingTitle.Text = $"INCOMING CHECKPOINT   ·   SLOT {incoming.Number}";
        IncomingName.Text = incoming.Name;
        IncomingStats.Text = Stats(incoming);
        CheckpointLabel.Text = preview.Source.Label;
        Targets.ItemsSource = preview.Current.Slots.Select(s => new SlotView(s));
        Targets.SelectedIndex = (preview.SuggestedSlot ?? 0) - 1;
        Targets.SelectionChanged += (_, _) => UpdatePreview();
        Confirm.Checked += (_, _) => Export.IsEnabled = Targets.SelectedItem != null;
        Confirm.Unchecked += (_, _) => Export.IsEnabled = false;
        Closing += (_, e) => e.Cancel = !Panel.IsEnabled;
        UpdatePreview();
    }

    private static string Stats(SlotView slot) => $"Level {slot.Level}   ·   {slot.Playtime}";

    private void UpdatePreview()
    {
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
        CurrentName.Text = slot.Name;
        CurrentStats.Text = slot.Empty ? "—" : Stats(slot);
        Archive.Text = slot.Empty ? "No character to archive" : "Archive in the library before export";
        Status.Text = slot.Empty ? $"Add the checkpoint to empty slot {slot.Number} in the copy."
            : $"Replace {slot.Name} in slot {slot.Number} of the copy.";
    }

    private async void CreateCopy(object sender, RoutedEventArgs e)
    {
        if (Targets.SelectedItem is not SlotView slot || Confirm.IsChecked != true) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export a new save outside EldenRing and the backup store",
            OverwritePrompt = false, // Core requires a new file, even if the name was taken after selection.
            FileName = $"ERSM-slot-{slot.Number}-{DateTime.Now:yyyyMMdd-HHmmss}.sl2",
            Filter = "Elden Ring save (*.sl2)|*.sl2"
        };
        if (dialog.ShowDialog(this) != true) return;
        Panel.IsEnabled = false;
        Status.Text = "Protecting the current save and verifying the new copy…";
        try
        {
            string path = dialog.FileName;
            await Task.Run(() => _store.ExportCharacter(_preview, slot.Slot.Number, path, confirmed: true));
            Exported = true;
            Targets.IsEnabled = Confirm.IsEnabled = Export.IsEnabled = false;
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
