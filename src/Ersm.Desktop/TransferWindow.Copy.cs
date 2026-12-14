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

    public TransferWindow(SaveEditor editor, CopyPreview current, SlotView clicked) : this(editor, current.Destination)
    {
        Title = "ERSM  •  Copy character";
        Heading.Text = "Copy character";
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(780, SystemParameters.WorkArea.Height);
        Source.Text = $"Destination   ·   Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(current.Destination)}";
        Source.ToolTip = current.Destination;
        SlotCards.Visibility = Visibility.Collapsed;
        CopySourcePanel.Visibility = FirstPicker.Visibility = RosterComparison.Visibility = Visibility.Visible;
        FirstLabel.Text = "SOURCE SLOT";
        AutomationProperties.SetName(FirstSlot, "Source slot");
        FirstSlot.ItemContainerStyle = (Style)FindResource("CopySourceSlot");
        Targets.ItemsSource = current.Current.Slots.Select(s => new SlotView(s));
        Targets.SelectedIndex = clicked.Empty ? clicked.Slot.Number - 1 : (current.SuggestedSlot ?? 0) - 1;
        FirstSlot.SelectionChanged += (_, _) => UpdateCopy(editor);
        Targets.SelectionChanged += (_, _) => UpdateCopy(editor);
        ThisSave.Click += (_, _) => SetCopySource(editor, current, clicked);
        OtherSave.Click += async (_, _) =>
        {
            var dialog = new OpenFileDialog
            {
                Title = "Choose a character source from the same Steam account",
                Filter = "Elden Ring saves (*.sl2, *.bak)|*.sl2;*.bak"
            };
            if (dialog.ShowDialog(this) == true)
                await OpenCopySourceAsync(editor, current.Before, dialog.FileName, clicked);
        };
        SetCopySource(editor, current, clicked);
    }

    private async Task OpenCopySourceAsync(SaveEditor editor, string before, string path, SlotView clicked)
    {
        Panel.IsEnabled = false;
        _copy = null;
        FirstSlot.ItemsSource = null;
        UpdateCopy(editor);
        CopyPath.Text = Path.GetFileName(path);
        CopyPath.ToolTip = path;
        CopyDetails.Text = "";
        ThisSave.IsEnabled = true;
        Status.Text = "Verifying both saves…";
        try
        {
            var preview = await Task.Run(() => editor.PreviewCopy(before, path));
            SetCopySource(editor, preview, clicked);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            CopyDetails.Text = "Source unavailable";
            Status.Text = ex.Message;
        }
        finally { Panel.IsEnabled = true; }
    }

    private void SetCopySource(SaveEditor editor, CopyPreview preview, SlotView clicked)
    {
        _copy = preview;
        ThisSave.IsEnabled = !preview.SameSave;
        CopyPath.Text = $"{(preview.SameSave ? "This save" : "Other save")}   ·   {Path.GetFileName(preview.SourcePath)}";
        CopyPath.ToolTip = preview.SourcePath;
        CopyDetails.Text = $"Steam ID {preview.Source.SteamId}   ·   Modified {preview.SourceModified:g}";
        FirstSlot.ItemsSource = preview.Source.Slots.Select(s => new SlotView(s));
        FirstSlot.SelectedIndex = preview.SameSave && !clicked.Empty ? clicked.Slot.Number - 1 : -1;
        UpdateCopy(editor);
    }

    private void UpdateCopy(SaveEditor editor)
    {
        _edit = null;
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
            Status.Text = "All ten slots are occupied. Choose which character to replace.";
            return;
        }
        CopySelection selection;
        try { selection = _copy.Select(from.Slot.Number, to.Slot.Number); }
        catch (InvalidDataException ex) { Status.Text = ex.Message; return; }

        ShowRosters(_copy.Current, selection.After, selection.Target.Number);
        if (selection.ReplacesCharacter)
        {
            ReplaceLabel.Text = $"Replace {to.Name} in slot {to.Number}.";
            Replace.Visibility = Visibility.Visible;
        }
        Status.Text = _copy.SameSave
            ? $"Copy {from.Name} to slot {to.Number}. The original stays in slot {from.Number}."
            : $"Copy {from.Name} from slot {from.Number} to slot {to.Number}. The other save stays unchanged.";
        _edit = new($"Copy {from.Name} from slot {from.Number} to slot {to.Number} ({to.Name}).",
            path => editor.ExportCopy(selection, path, confirmed: true, replace: selection.ReplacesCharacter),
            () => editor.ApplyCopy(selection, confirmed: true, replace: selection.ReplacesCharacter));
        Confirm.IsEnabled = true;
    }
}
