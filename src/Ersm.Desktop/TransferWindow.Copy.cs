using System.IO;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class TransferWindow
{
    private CopyPreview? _copy;
    private readonly string? _olderSource;

    public TransferWindow(SaveEditor editor, CopyPreview current, SlotView? clicked,
        IReadOnlyList<SaveView>? sources = null) : this(editor, current.Destination)
    {
        Width = 850;
        MinWidth = 690;
        Height = Math.Min(790, SystemParameters.WorkArea.Height);
        Source.Text = $"Destination   ·   Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(current.Destination)}";
        Source.ToolTip = current.Destination;
        SlotCards.Visibility = SlotPickers.Visibility = Visibility.Collapsed;
        CopySourcePanel.Visibility = CopyPickers.Visibility = Visibility.Visible;
        CopyTargets.ItemsSource = current.Current.Slots.Select(s => new SlotView(s));
        CopyTargets.SelectedIndex = clicked is { Empty: true } ? clicked.Slot.Number - 1 : (current.SuggestedSlot ?? 0) - 1;
        CopySources.SelectionChanged += (_, _) => UpdateCopy(editor);
        CopyTargets.SelectionChanged += (_, _) => UpdateCopy(editor);
        ThisSave.Click += async (_, _) =>
            await OpenCopySourceAsync(editor, current.Before, current.Destination, clicked);
        var older = sources?.Where(s => s.CanMigrateFrom)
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

    private async Task OpenCopySourceAsync(SaveEditor editor, string before, string path, SlotView? clicked,
        string? expectedHash = null)
    {
        Panel.IsEnabled = false;
        _copy = null;
        CopySources.ItemsSource = null;
        FromLabel.Text = "SOURCE CHARACTER";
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
        finally
        {
            Panel.IsEnabled = true;
            UpdateActions();
        }
    }

    private void SetCopySource(SaveEditor editor, CopyPreview preview, SlotView? clicked)
    {
        _copy = preview;
        ThisSave.IsEnabled = !preview.SameSave;
        OlderSave.IsEnabled = !preview.SourcePath.Equals(_olderSource, StringComparison.OrdinalIgnoreCase);
        CopyPath.Text = $"{(preview.SameSave ? "This save" : "Other save")}   ·   {Path.GetFileName(preview.SourcePath)}";
        CopyPath.ToolTip = preview.SourcePath;
        CopyDetails.Text = $"SL2 v{preview.Source.Version}   ·   Steam ID {preview.Source.SteamId}   ·   Modified {preview.SourceModified:g}";
        FromLabel.Text = $"SOURCE CHARACTER   ·   v{preview.Source.Version}";
        CopySources.ItemsSource = preview.Source.Slots.Select(s => new SlotView(s, preview.SourceIssue(s.Number)));
        CopySources.SelectedIndex = preview.SameSave && clicked is { Empty: false } ? clicked.Slot.Number - 1 : -1;
        UpdateCopy(editor);
    }

    private void UpdateCopy(SaveEditor editor)
    {
        SetEdit(null);
        bool migration = _copy?.IsMigration == true;
        Heading.Text = migration ? "Migrate character   ·   v251 → v260" : "Copy character";
        Title = $"ERSM  •  {Heading.Text}";
        if (_copy == null) return;
        if (CopySources.SelectedItem is not SlotView { Empty: false } from)
        {
            Status.Text = migration ? "Choose a v251 character. Hover over an unavailable slot to see why it cannot migrate."
                : _copy.Source.Slots.All(s => s.Character == null)
                    ? "This save has no characters. Choose another save." : "Choose a character from the source save.";
            return;
        }
        if (CopyTargets.SelectedItem is not SlotView to)
        {
            Status.Text = "Choose a destination slot on the right.";
            return;
        }
        CopySelection selection;
        try { selection = _copy.Select(from.Slot.Number, to.Slot.Number); }
        catch (InvalidDataException ex) { Status.Text = ex.Message; return; }

        string summary = selection.ReplacesCharacter
            ? $"Replace {to.Name} in slot {to.Number} with {from.Name} from slot {from.Number}. ERSM has no undo."
            : $"{(migration ? "Migrate" : "Copy")} {from.Name} from slot {from.Number} to empty slot {to.Number}.";
        if (_copy.ChangesAccount)
            AccountLabel.Text = $"I own both accounts. Change the copy’s Steam ID from {_copy.Source.SteamId} to {_copy.Current.SteamId}.";
        SetEdit(new(summary,
            (path, accountConfirmed) => editor.ExportCopy(selection, path, confirmed: true,
                replace: selection.ReplacesCharacter, confirmAccountChange: accountConfirmed),
            accountConfirmed => editor.ApplyCopy(selection, confirmed: true,
                replace: selection.ReplacesCharacter, confirmAccountChange: accountConfirmed)),
            selection.ReplacesCharacter ? $"Replace Steam slot {to.Number}" : null);
    }
}
