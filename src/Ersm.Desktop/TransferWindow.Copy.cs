using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class TransferWindow
{
    private CopyPreview? _copy;

    public TransferWindow(BackupStore store, CopyPreview current, SlotView clicked) : this()
    {
        Title = "ERSM  •  Copy character";
        Heading.Text = "Copy character";
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(780, SystemParameters.WorkArea.Height);
        Source.Text = $"Destination   ·   Steam ID {store.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(current.Destination)}";
        Source.ToolTip = current.Destination;
        SlotCards.Visibility = Visibility.Collapsed;
        CopySourcePanel.Visibility = FirstPicker.Visibility = RosterComparison.Visibility = Visibility.Visible;
        FirstLabel.Text = "SOURCE SLOT";
        AutomationProperties.SetName(FirstSlot, "Source slot");
        FirstSlot.ItemContainerStyle = (Style)FindResource("CopySourceSlot");
        Targets.ItemsSource = current.Current.Slots.Select(s => new SlotView(s));
        Targets.SelectedIndex = clicked.Empty ? clicked.Slot.Number - 1 : (current.SuggestedSlot ?? 0) - 1;
        FirstSlot.SelectionChanged += (_, _) => UpdateCopy(store);
        Targets.SelectionChanged += (_, _) => UpdateCopy(store);
        ThisSave.Click += (_, _) => SetCopySource(store, current, clicked);
        OtherSave.Click += async (_, _) =>
        {
            var dialog = new OpenFileDialog
            {
                Title = "Choose a character source from the same Steam account",
                Filter = "Elden Ring saves (*.sl2, *.bak)|*.sl2;*.bak"
            };
            if (dialog.ShowDialog(this) == true)
                await OpenCopySourceAsync(store, current.Before, dialog.FileName, clicked);
        };
        SetCopySource(store, current, clicked);
    }

    private async Task OpenCopySourceAsync(BackupStore store, string before, string path, SlotView clicked)
    {
        Panel.IsEnabled = false;
        _copy = null;
        FirstSlot.ItemsSource = null;
        UpdateCopy(store);
        CopyPath.Text = Path.GetFileName(path);
        CopyPath.ToolTip = path;
        CopyDetails.Text = "";
        ThisSave.IsEnabled = true;
        Status.Text = "Verifying both saves…";
        try
        {
            var preview = await Task.Run(() => store.PreviewCopy(before, path));
            SetCopySource(store, preview, clicked);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            CopyDetails.Text = "Source unavailable";
            Status.Text = ex.Message;
        }
        finally { Panel.IsEnabled = true; }
    }

    private void SetCopySource(BackupStore store, CopyPreview preview, SlotView clicked)
    {
        _copy = preview;
        ThisSave.IsEnabled = !preview.SameSave;
        CopyPath.Text = $"{(preview.SameSave ? "This save" : "Other save")}   ·   {Path.GetFileName(preview.SourcePath)}";
        CopyPath.ToolTip = preview.SourcePath;
        CopyDetails.Text = $"Steam ID {preview.Source.SteamId}   ·   Modified {preview.SourceModified:g}";
        FirstSlot.ItemsSource = preview.Source.Slots.Select(s => new SlotView(s));
        FirstSlot.SelectedIndex = preview.SameSave && !clicked.Empty ? clicked.Slot.Number - 1 : -1;
        UpdateCopy(store);
    }

    private void UpdateCopy(BackupStore store)
    {
        _export = null;
        Confirm.IsChecked = Replace.IsChecked = false;
        Confirm.IsEnabled = false;
        Replace.Visibility = Visibility.Collapsed;
        CopyRows.ItemsSource = _copy?.Current.Slots.Select(slot => new
        {
            Before = new SlotView(slot).Summary, After = "—", Changed = false
        });
        if (_copy == null) return;
        if (FirstSlot.SelectedItem is not SlotView { Empty: false } from)
        {
            Status.Text = _copy.Source.Slots.All(s => s.Character == null)
                ? "This save has no characters. Choose another save." : "Choose a character from the source save.";
            return;
        }
        if (Targets.SelectedItem is not SlotView to)
        {
            Status.Text = "All ten slots are occupied. Choose which character to replace in the copy.";
            return;
        }
        CopySelection selection;
        try { selection = _copy.Select(from.Slot.Number, to.Slot.Number); }
        catch (InvalidDataException ex) { Status.Text = ex.Message; return; }

        CopyRows.ItemsSource = _copy.Current.Slots.Zip(selection.After.Slots, (before, after) => new
        {
            Before = new SlotView(before).Summary,
            After = new SlotView(after).Summary,
            Changed = before.Number == selection.Target.Number
        });
        if (selection.ReplacesCharacter)
        {
            ReplaceLabel.Text = $"Replace {to.Name} in slot {to.Number} of the exported save and archive the original in the library.";
            Replace.Visibility = Visibility.Visible;
        }
        Status.Text = _copy.SameSave
            ? $"Copy {from.Name} to slot {to.Number}. The original stays in slot {from.Number}."
            : $"Copy {from.Name} from slot {from.Number} to slot {to.Number}. Both input files stay unchanged.";
        _fileLabel = $"copy-{from.Number}-to-{to.Number}";
        _export = path => store.ExportCopy(selection, path, confirmed: true, replace: selection.ReplacesCharacter);
        Confirm.IsEnabled = true;
    }
}
