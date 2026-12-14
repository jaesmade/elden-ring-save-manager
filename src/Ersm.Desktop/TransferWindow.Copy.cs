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
    private readonly string? _olderSource;

    public TransferWindow(SaveEditor editor, CopyPreview current, SlotView clicked,
        IReadOnlyList<SaveView>? sources = null) : this(editor, current.Destination)
    {
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(810, SystemParameters.WorkArea.Height);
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
        var older = sources?.Where(s => s.Roster?.Version == 251 && s.Sha256 != null)
            .DistinctBy(s => s.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        if (older is [var source])
        {
            _olderSource = source.Path;
            OlderSave.Visibility = Visibility.Visible;
            OlderSave.ToolTip = $"{source.Account}\n{source.Path}";
            OlderSave.Click += async (_, _) =>
                await OpenCopySourceAsync(editor, current.Before, source.Path, clicked, source.Sha256);
        }
        OtherSave.Click += async (_, _) =>
        {
            var dialog = new OpenFileDialog
            {
                Title = "Choose a v260 save from this account or a v251 save to migrate",
                Filter = "Elden Ring saves (*.sl2, *.bak)|*.sl2;*.bak"
            };
            if (editor.CanApply)
                dialog.InitialDirectory = Directory.GetParent(current.Destination)!.Parent!.FullName;
            if (dialog.ShowDialog(this) == true)
                await OpenCopySourceAsync(editor, current.Before, dialog.FileName, clicked);
        };
        SetCopySource(editor, current, clicked);
    }

    private async Task OpenCopySourceAsync(SaveEditor editor, string before, string path, SlotView clicked,
        string? expectedHash = null)
    {
        Panel.IsEnabled = false;
        _copy = null;
        FirstSlot.ItemsSource = null;
        UpdateCopy(editor);
        CopyPath.Text = Path.GetFileName(path);
        CopyPath.ToolTip = path;
        CopyDetails.Text = "";
        ThisSave.IsEnabled = true;
        OlderSave.IsEnabled = true;
        Status.Text = "Verifying both saves…";
        try
        {
            var preview = await Task.Run(() => editor.PreviewCopy(before, path));
            if (expectedHash != null && preview.SourceHash != expectedHash)
                throw new InvalidDataException("The v251 save changed. Refresh the dashboard and try again.");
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
        OlderSave.IsEnabled = !preview.SourcePath.Equals(_olderSource, StringComparison.OrdinalIgnoreCase);
        CopyPath.Text = $"{(preview.SameSave ? "This save" : "Other save")}   ·   {Path.GetFileName(preview.SourcePath)}";
        CopyPath.ToolTip = preview.SourcePath;
        CopyDetails.Text = $"SL2 v{preview.Source.Version}   ·   Steam ID {preview.Source.SteamId}   ·   Modified {preview.SourceModified:g}";
        FirstSlot.ItemsSource = preview.Source.Slots.Select(s => new SlotView(s, preview.SourceIssue(s.Number)));
        FirstSlot.SelectedIndex = preview.SameSave && !clicked.Empty ? clicked.Slot.Number - 1 : -1;
        UpdateCopy(editor);
    }

    private void UpdateCopy(SaveEditor editor)
    {
        _edit = null;
        Confirm.IsChecked = Replace.IsChecked = ConfirmAccount.IsChecked = false;
        Confirm.IsEnabled = false;
        Replace.Visibility = ConfirmAccount.Visibility = Visibility.Collapsed;
        bool migration = _copy?.IsMigration == true;
        Heading.Text = migration ? "Migrate character   ·   v251 → v260" : "Copy character";
        Title = $"ERSM  •  {Heading.Text}";
        Notice.Text = migration
            ? "Back up your save first. Load and save the character in game to upgrade it. Loading and DLC are unverified."
            : "The other nine slots stay unchanged. In-game and DLC compatibility are unverified.";
        CopyRows.ItemsSource = _copy?.Current.Slots.Select(slot => new
        {
            Before = new SlotView(slot).Summary, After = "—", Changed = false
        });
        if (_copy == null) return;
        if (FirstSlot.SelectedItem is not SlotView { Empty: false } from)
        {
            Status.Text = migration ? "Choose a v251 character. Hover over an unavailable slot to see why it cannot migrate."
                : _copy.Source.Slots.All(s => s.Character == null)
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
        string summary = migration
            ? $"Migrate {from.Name} from v251 slot {from.Number} to v260 slot {to.Number} ({to.Name})."
            : $"Copy {from.Name} from slot {from.Number} to slot {to.Number} ({to.Name}).";
        if (_copy.ChangesAccount)
        {
            string change = $"Change the copy’s Steam ID from {_copy.Source.SteamId} to {_copy.Current.SteamId}.";
            AccountLabel.Text = $"I own both accounts. {change}";
            ConfirmAccount.Visibility = Visibility.Visible;
            summary += $"\n{change}";
        }
        Status.Text = _copy.SameSave
            ? $"Copy {from.Name} to slot {to.Number}. The original stays in slot {from.Number}."
            : $"{from.Name}   ·   Slot {from.Number} → {to.Number}. The source save stays unchanged.";
        _edit = new(summary,
            (path, accountConfirmed) => editor.ExportCopy(selection, path, confirmed: true,
                replace: selection.ReplacesCharacter, confirmAccountChange: accountConfirmed),
            accountConfirmed => editor.ApplyCopy(selection, confirmed: true,
                replace: selection.ReplacesCharacter, confirmAccountChange: accountConfirmed));
        Confirm.IsEnabled = true;
    }
}
