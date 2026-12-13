using System.IO;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class TransferWindow : Window
{
    private Action<string>? _export;
    private readonly string _saveFileName;

    private TransferWindow(SaveEditor editor)
    {
        _saveFileName = editor.SaveFileName;
        InitializeComponent();
        Confirm.Checked += (_, _) => Export.IsEnabled = _export != null && ReplacementConfirmed;
        Replace.Checked += (_, _) => Export.IsEnabled = _export != null && Confirm.IsChecked == true;
        Replace.Unchecked += (_, _) => Export.IsEnabled = false;
        Confirm.Unchecked += (_, _) => Export.IsEnabled = false;
        Closing += (_, e) => e.Cancel = !Panel.IsEnabled;
    }

    private bool ReplacementConfirmed => Replace.Visibility == Visibility.Collapsed || Replace.IsChecked == true;

    private void ShowRosters(SaveRoster current, SaveRoster proposed, int changedSlot)
    {
        CopyRows.ItemsSource = current.Slots.Zip(proposed.Slots, (before, after) => new
        {
            Before = new SlotView(before).Summary,
            After = new SlotView(after).Summary,
            Changed = before.Number == changedSlot
        });
    }

    public TransferWindow(SaveEditor editor, DeletionPreview preview) : this(editor)
    {
        var slot = new SlotView(preview.Selected);
        Title = "ERSM  •  Deletion preview";
        Heading.Text = "Deletion preview";
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(750, SystemParameters.WorkArea.Height);
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = SlotCards.Visibility = Export.Visibility = Visibility.Collapsed;
        DeletionSummary.Visibility = RosterComparison.Visibility = Visibility.Visible;
        DeletionSummary.Text = $"Slot {slot.Number}   ·   {slot.Name}   ·   {Stats(slot)}";
        AfterLabel.Text = "PROPOSED ROSTER   ·   PREVIEW ONLY";
        ShowRosters(preview.Current, preview.Proposed, preview.Selected.Number);
        Notice.Text = $"Slot {slot.Number} would become free in an exported copy."
            + (preview.LastCharacter ? " This is the last character. The proposed roster would be empty." : "");
        Status.Text = "Preview only. Deletion is disabled pending in-game checks.";
        Confirm.Visibility = Visibility.Collapsed;
        Cancel.Content = "Close";
    }

    public TransferWindow(SaveEditor editor, SaveView view) : this(editor, view,
        view.Roster!.Slots.First(s => s.Character != null).Number, null) { }

    public TransferWindow(SaveEditor editor, SaveView view, int first, int? second) : this(editor)
    {
        Title = "ERSM  •  Swap slots";
        Heading.Text = "Swap slots on a copy";
        Source.Text = $"{view.Account}   ·   {view.Format}   ·   {view.Timestamp}";
        Source.ToolTip = view.Path;
        FirstPicker.Visibility = Visibility.Visible;
        TargetLabel.Text = "SECOND SLOT";
        Notice.Text = "ERSM exchanges both slots in a new file. The original stays unchanged. In-game and DLC compatibility are unverified.";
        Confirm.Content = "I reviewed both slots, closed the game and waited for Steam Cloud to finish.";
        FirstSlot.ItemsSource = view.Slots;
        Targets.ItemsSource = view.Slots;
        FirstSlot.SelectedIndex = first - 1;
        Targets.SelectedIndex = (second ?? 0) - 1;
        FirstSlot.SelectionChanged += (_, _) => UpdateSwap(editor, view);
        Targets.SelectionChanged += (_, _) => UpdateSwap(editor, view);
        UpdateSwap(editor, view);
    }

    private void UpdateSwap(SaveEditor editor, SaveView view)
    {
        _export = null;
        Confirm.IsChecked = Confirm.IsEnabled = false;
        CurrentTitle.Text = IncomingTitle.Text = "AFTER SWAP";
        CurrentName.Text = IncomingName.Text = "—";
        CurrentStats.Text = IncomingStats.Text = CurrentDetail.Text = IncomingDetail.Text = "";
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
        CurrentDetail.Text = $"From slot {b.Number}";
        IncomingDetail.Text = $"From slot {a.Number}";
        Status.Text = "Both slots will move together. The other eight slots stay unchanged.";
        _export = path => editor.ExportSwap(swap, path, confirmed: true);
        Confirm.IsEnabled = true;
    }

    public TransferWindow(SaveEditor editor, PackagePreview preview) : this(editor)
    {
        Title = "ERSM  •  Import character";
        Heading.Text = "Import a character on a copy";
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v{preview.Current.Version}   ·   ERSM package v1";
        Source.ToolTip = preview.Destination;
        var incoming = new SlotView(preview.Incoming);
        IncomingTitle.Text = $"IMPORTED CHARACTER   ·   SLOT {incoming.Number}";
        IncomingDetail.Text = Path.GetFileName(preview.PackagePath);
        IncomingDetail.ToolTip = preview.PackagePath;
        Action<int, string> write = (slot, path) => editor.ExportCharacter(preview, slot, path,
            confirmed: true, replace: preview.Current.Slots[slot - 1].Character != null);
        IncomingName.Text = incoming.Name;
        IncomingStats.Text = Stats(incoming);
        Targets.ItemsSource = preview.Current.Slots.Select(s => new SlotView(s));
        Targets.SelectedIndex = (preview.SuggestedSlot ?? 0) - 1;
        Targets.SelectionChanged += (_, _) => UpdatePreview(write);
        UpdatePreview(write);
    }

    private static string Stats(SlotView slot) => $"Level {slot.Level}   ·   {slot.Playtime}";

    private void UpdatePreview(Action<int, string> write)
    {
        _export = null;
        Confirm.IsChecked = Replace.IsChecked = false;
        Replace.Visibility = Visibility.Collapsed;
        Confirm.IsEnabled = Targets.SelectedItem != null;
        if (Targets.SelectedItem is not SlotView slot)
        {
            CurrentTitle.Text = "CURRENT SLOT";
            CurrentName.Text = "Choose a slot";
            CurrentStats.Text = CurrentDetail.Text = "";
            Status.Text = "All ten slots are occupied. Choose which character to replace in the copy.";
            return;
        }
        CurrentTitle.Text = $"CURRENT SLOT {slot.Number}";
        _export = path => write(slot.Slot.Number, path);
        CurrentName.Text = slot.Name;
        CurrentStats.Text = slot.Empty ? "—" : Stats(slot);
        if (!slot.Empty)
        {
            ReplaceLabel.Text = $"Replace {slot.Name} in slot {slot.Number} of the exported save.";
            Replace.Visibility = Visibility.Visible;
        }
        Status.Text = slot.Empty ? $"Add the character to empty slot {slot.Number} in the copy."
            : $"Replace {slot.Name} in slot {slot.Number} of the copy.";
    }

    private async void CreateCopy(object sender, RoutedEventArgs e)
    {
        if (_export is not { } export || Confirm.IsChecked != true || !ReplacementConfirmed) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export a new save outside the EldenRing directory",
            OverwritePrompt = false, // Core requires a new file, even if the name was taken after selection.
            FileName = _saveFileName,
            Filter = "Elden Ring save (*.sl2)|*.sl2"
        };
        if (dialog.ShowDialog(this) != true) return;
        Panel.IsEnabled = false;
        Status.Text = "Verifying the edited save…";
        try
        {
            string path = dialog.FileName;
            await Task.Run(() => export(path));
            CopySourcePanel.IsEnabled = Replace.IsEnabled = false;
            FirstSlot.IsEnabled = Targets.IsEnabled = Confirm.IsEnabled = Export.IsEnabled = false;
            Cancel.Content = "Close";
            Status.Text = $"Verified copy saved to {path}";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Confirm.IsChecked = false;
            Status.Text = $"Export failed. {ex.Message}";
        }
        finally { Panel.IsEnabled = true; }
    }
}
