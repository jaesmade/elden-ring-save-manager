using System.IO;
using System.Windows;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class TransferWindow : Window
{
    private sealed record RosterEdit(string Summary, Action<string, bool> Export, Action<bool> Apply)
    {
        public RosterEdit(string summary, Action<string> export, Action apply)
            : this(summary, (path, _) => export(path), _ => apply()) { }
    }
    private RosterEdit? _edit;
    private readonly string _saveFileName;
    private readonly string? _steamTarget;
    public bool RefreshRequired { get; private set; }

    private TransferWindow(SaveEditor editor, string destination)
    {
        _saveFileName = editor.SaveFileName;
        InitializeComponent();
        if (editor.CanApply)
        {
            _steamTarget = $"Steam ID {editor.SteamId}\n{destination}";
            Apply.Visibility = Visibility.Visible;
            Apply.ToolTip = _steamTarget;
        }
        Confirm.Checked += UpdateActions;
        Confirm.Unchecked += UpdateActions;
        Replace.Checked += UpdateActions;
        Replace.Unchecked += UpdateActions;
        ConfirmAccount.Checked += UpdateActions;
        ConfirmAccount.Unchecked += UpdateActions;
        Closing += (_, e) => e.Cancel = !Panel.IsEnabled;
    }

    private bool Ready => _edit != null && Confirm.IsChecked == true
        && (_copy?.ChangesAccount != true || ConfirmAccount.IsChecked == true)
        && (Replace.Visibility == Visibility.Collapsed || Replace.IsChecked == true);

    private void UpdateActions(object sender, RoutedEventArgs e)
    {
        Export.IsEnabled = Ready;
        Apply.IsEnabled = Ready && _steamTarget != null;
    }

    private void ShowRosters(SaveRoster current, SaveRoster proposed, int changedSlot)
    {
        CopyRows.ItemsSource = current.Slots.Zip(proposed.Slots, (before, after) => new
        {
            Before = new SlotView(before).Summary,
            After = new SlotView(after).Summary,
            Changed = before.Number == changedSlot
        });
    }

    public TransferWindow(SaveEditor editor, DeletionPreview preview) : this(editor, preview.Destination)
    {
        var slot = new SlotView(preview.Selected);
        Title = "ERSM  •  Deletion preview";
        Heading.Text = "Delete character";
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(750, SystemParameters.WorkArea.Height);
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = SlotCards.Visibility = Visibility.Collapsed;
        DeletionSummary.Visibility = RosterComparison.Visibility = Visibility.Visible;
        DeletionSummary.Text = $"Slot {slot.Number}   ·   {slot.Name}   ·   {Stats(slot)}";
        ShowRosters(preview.Current, preview.Proposed, preview.Selected.Number);
        Notice.Text = $"Slot {slot.Number} will be marked empty. Its inactive data remains in the file until reused. "
            + "Loading and slot reuse have not been verified in game. Keep a separate copy before testing.";
        string warning = preview.LastCharacter ? " This is the last character. The roster will be empty." : "";
        ReplaceLabel.Text = $"Delete {slot.Name} from slot {slot.Number}.{warning}";
        Replace.Visibility = Visibility.Visible;
        Status.Text = "Experimental deletion. ERSM has no undo.";
        _edit = new($"Delete {slot.Name} from slot {slot.Number} (level {slot.Level}).{warning}",
            path => editor.ExportDeletion(preview, path, confirmed: true),
            () => editor.ApplyDeletion(preview, confirmed: true));
    }

    public TransferWindow(SaveEditor editor, SaveView view) : this(editor, view,
        view.Roster!.Slots.First(s => s.Character != null).Number, null) { }

    public TransferWindow(SaveEditor editor, SaveView view, int first, int? second) : this(editor, view.Path)
    {
        Title = "ERSM  •  Swap slots";
        Heading.Text = "Swap slots";
        Source.Text = $"{view.Account}   ·   {view.Format}   ·   {view.Timestamp}";
        Source.ToolTip = view.Path;
        FirstPicker.Visibility = Visibility.Visible;
        TargetLabel.Text = "SECOND SLOT";
        Notice.Text = "ERSM exchanges both slots. In-game and DLC compatibility are unverified.";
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
        _edit = null;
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
        _edit = new($"Swap slot {a.Number} ({a.Name}) with slot {b.Number} ({b.Name}).",
            path => editor.ExportSwap(swap, path, confirmed: true),
            () => editor.ApplySwap(swap, confirmed: true));
        Confirm.IsEnabled = true;
    }

    public TransferWindow(SaveEditor editor, PackagePreview preview) : this(editor, preview.Destination)
    {
        Title = "ERSM  •  Import character";
        Heading.Text = "Import a character";
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v{preview.Current.Version}   ·   ERSM package v1";
        Source.ToolTip = preview.Destination;
        var incoming = new SlotView(preview.Incoming);
        IncomingTitle.Text = $"IMPORTED CHARACTER   ·   SLOT {incoming.Number}";
        IncomingDetail.Text = Path.GetFileName(preview.PackagePath);
        IncomingDetail.ToolTip = preview.PackagePath;
        IncomingName.Text = incoming.Name;
        IncomingStats.Text = Stats(incoming);
        Targets.ItemsSource = preview.Current.Slots.Select(s => new SlotView(s));
        Targets.SelectedIndex = (preview.SuggestedSlot ?? 0) - 1;
        Targets.SelectionChanged += (_, _) => UpdatePreview(editor, preview);
        UpdatePreview(editor, preview);
    }

    private static string Stats(SlotView slot) => $"Level {slot.Level}   ·   {slot.Playtime}";

    private void UpdatePreview(SaveEditor editor, PackagePreview preview)
    {
        _edit = null;
        Confirm.IsChecked = Replace.IsChecked = false;
        Replace.Visibility = Visibility.Collapsed;
        Confirm.IsEnabled = Targets.SelectedItem != null;
        if (Targets.SelectedItem is not SlotView slot)
        {
            CurrentTitle.Text = "CURRENT SLOT";
            CurrentName.Text = "Choose a slot";
            CurrentStats.Text = CurrentDetail.Text = "";
            Status.Text = "All ten slots are occupied. Choose which character to replace.";
            return;
        }
        CurrentTitle.Text = $"CURRENT SLOT {slot.Number}";
        int target = slot.Slot.Number;
        _edit = new($"Import {preview.Incoming.Character!.Name} into slot {slot.Number} ({slot.Name}).",
            path => editor.ExportCharacter(preview, target, path, confirmed: true, replace: !slot.Empty),
            () => editor.ApplyCharacter(preview, target, confirmed: true, replace: !slot.Empty));
        CurrentName.Text = slot.Name;
        CurrentStats.Text = slot.Empty ? "—" : Stats(slot);
        if (!slot.Empty)
        {
            ReplaceLabel.Text = $"Replace {slot.Name} in slot {slot.Number}.";
            Replace.Visibility = Visibility.Visible;
        }
        Status.Text = slot.Empty ? $"Add the character to empty slot {slot.Number}."
            : $"Replace {slot.Name} in slot {slot.Number}.";
    }

    private async void CreateCopy(object sender, RoutedEventArgs e)
    {
        if (!Ready || _edit is not { } edit) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export a new save outside the EldenRing directory",
            OverwritePrompt = false, // Core requires a new file, even if the name was taken after selection.
            FileName = _saveFileName,
            Filter = "Elden Ring save (*.sl2)|*.sl2"
        };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        bool accountConfirmed = ConfirmAccount.IsChecked == true;
        await SaveAsync(() => edit.Export(path, accountConfirmed), $"Verified copy saved to {path}");
    }

    private async void ApplyToSteam(object sender, RoutedEventArgs e)
    {
        if (!Ready || _edit is not { } edit || _steamTarget == null) return;
        string message = $"{edit.Summary}\n\nReplace the selected Steam save?\n{_steamTarget}\n\n"
            + "Experimental edit. The game may fail to load this save. Keep your own backup. ERSM has no undo.";
        if (MessageBox.Show(this, message, "Apply to Steam save", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        RefreshRequired = true;
        bool accountConfirmed = ConfirmAccount.IsChecked == true;
        await SaveAsync(() => edit.Apply(accountConfirmed), $"Updated and verified {_saveFileName}. Close to reload the roster.");
    }

    private async Task SaveAsync(Action write, string success)
    {
        Panel.IsEnabled = false;
        Status.Text = "Verifying the edited save…";
        try
        {
            await Task.Run(write);
            Status.Text = success;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Confirm.IsChecked = ConfirmAccount.IsChecked = false;
            if (!RefreshRequired)
            {
                Status.Text = $"Export failed. {ex.Message}";
                return;
            }
            Status.Text = $"Steam edit could not be verified. {ex.Message} Close to reload the roster.";
        }
        finally { Panel.IsEnabled = true; }
        // Reopen the roster before retrying any in-place edit, including an uncertain replacement.
        _edit = null;
        CopySourcePanel.IsEnabled = Replace.IsEnabled = ConfirmAccount.IsEnabled = false;
        FirstSlot.IsEnabled = Targets.IsEnabled = Confirm.IsEnabled = Export.IsEnabled = Apply.IsEnabled = false;
        Cancel.Content = "Close";
    }
}
