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
    public bool RefreshRequired { get; private set; }
    public string? ResultMessage { get; private set; }
    public string? DestinationPath { get; }

    private TransferWindow(SaveEditor editor, string destination, bool exportOnly = false)
    {
        _saveFileName = editor.SaveFileName;
        InitializeComponent();
        if (editor.CanApply && !exportOnly)
        {
            DestinationPath = destination;
            Apply.Visibility = Visibility.Visible;
            Apply.ToolTip = $"Steam ID {editor.SteamId}\n{destination}";
            Notice.Text = "Wait for Steam Cloud to finish. Saving updates ER0000.sl2 immediately. Keep your own backup.";
        }
        else
        {
            Notice.Text = exportOnly ? "Custom looks are export-only. Check the new character offline in game."
                : "Export creates a new file and leaves the original untouched.";
            Export.Background = (System.Windows.Media.Brush)FindResource("Gold");
            Export.Foreground = Background;
        }
        ConfirmAccount.Checked += (_, _) => UpdateActions();
        ConfirmAccount.Unchecked += (_, _) => UpdateActions();
        Closing += (_, e) => e.Cancel = !Panel.IsEnabled;
    }

    private bool Ready => _edit != null && Panel.IsEnabled
        && (_copy?.ChangesAccount != true || ConfirmAccount.IsChecked == true);

    private void SetEdit(RosterEdit? edit, string? destructiveAction = null)
    {
        _edit = edit;
        ConfirmAccount.IsChecked = false;
        ConfirmAccount.Visibility = edit != null && _copy?.ChangesAccount == true
            ? Visibility.Visible : Visibility.Collapsed;
        if (edit != null) Status.Text = edit.Summary;
        Apply.Content = destructiveAction ?? "Save to Steam";
        Apply.SetResourceReference(BackgroundProperty, destructiveAction == null ? "Gold" : "Warning");
        UpdateActions();
    }

    private void UpdateActions()
    {
        Export.IsEnabled = Ready;
        Apply.IsEnabled = Ready && DestinationPath != null;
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

    public TransferWindow(SaveEditor editor, CreationPreview preview)
        : this(editor, preview.Destination, exportOnly: !preview.Draft.Looks.IsEmpty)
    {
        var draft = preview.Draft;
        Title = "ERSM  •  Create character";
        Heading.Text = $"Create {draft.Name} in slot {draft.Slot:D2}";
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(700, SystemParameters.WorkArea.Height);
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = SlotCards.Visibility = Visibility.Collapsed;
        DeletionSummary.Visibility = RosterComparison.Visibility = Visibility.Visible;
        DeletionSummary.Text = $"{draft.Origin.Name}   ·   {draft.Body}   ·   {draft.Appearance}   ·   {draft.Age}   ·   Keepsake {draft.Keepsake}{draft.LooksSummary}";
        ShowRosters(preview.Current, preview.Proposed, draft.Slot);
        string summary = preview.Template.IsNative
            ? $"Native start · v260 with DLC · Slot {draft.Slot:D2} · 0s playtime"
            : $"Uses the world and playtime from {Path.GetFileName(preview.Template.FilePath)}, slot {preview.Template.SourceSlot:D2}. Experimental. Test an export offline first.";
        SetEdit(new(summary,
            path => editor.ExportCreation(preview, path, confirmed: true),
            () => editor.ApplyCreation(preview, confirmed: true)), $"Create in Steam slot {draft.Slot:D2}");
    }

    public TransferWindow(SaveEditor editor, CharacterEditPreview preview) : this(editor, preview.Destination)
    {
        var slot = new SlotView(preview.Original);
        Title = "ERSM  •  Edit character";
        Heading.Text = $"Edit character   ·   Slot {slot.Number}";
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = Visibility.Collapsed;
        CharacterFields.Visibility = Visibility.Visible;
        CurrentTitle.Text = "CURRENT";
        IncomingTitle.Text = "PROPOSED";
        CurrentName.Text = slot.Name;
        CurrentStats.Text = IncomingStats.Text = Stats(slot);
        CurrentDetail.Visibility = IncomingDetail.Visibility = Visibility.Collapsed;
        EditedName.Text = slot.Name;
        EditedName.TextChanged += (_, _) => UpdateName();
        ResetName.Click += (_, _) =>
        {
            EditedName.Text = slot.Name;
            EditedName.Focus();
            EditedName.SelectAll();
        };
        Loaded += (_, _) => { EditedName.Focus(); EditedName.SelectAll(); };
        UpdateName();

        void UpdateName()
        {
            string name = EditedName.Text;
            string? error = CharacterDraft.NameError(name);
            NameLength.Text = $"{name.Length} / 16 UTF-16 units";
            NameLength.SetResourceReference(ForegroundProperty, error == null ? "Muted" : "Warning");
            ResetName.IsEnabled = name != slot.Name;
            IncomingName.Text = error == null ? name : "—";
            if (error != null || name == slot.Name)
            {
                SetEdit(null);
                Status.Text = error ?? "Enter a new name to review the change.";
                return;
            }
            var draft = preview.WithName(name);
            SetEdit(new($"Rename {slot.Name} to {name} in slot {slot.Number}.",
                path => editor.ExportCharacterEdit(draft, path, confirmed: true),
                () => editor.ApplyCharacterEdit(draft, confirmed: true)), $"Rename in Steam slot {slot.Number}");
        }
    }

    public TransferWindow(SaveEditor editor, DeletionPreview preview) : this(editor, preview.Destination)
    {
        var slot = new SlotView(preview.Selected);
        Title = "ERSM  •  Deletion preview";
        Heading.Text = "Delete character";
        Width = 810;
        MinWidth = 690;
        Height = Math.Min(655, SystemParameters.WorkArea.Height);
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = SlotCards.Visibility = Visibility.Collapsed;
        DeletionSummary.Visibility = RosterComparison.Visibility = Visibility.Visible;
        DeletionSummary.Text = $"Slot {slot.Number}   ·   {slot.Name}   ·   {Stats(slot)}";
        ShowRosters(preview.Current, preview.Proposed, preview.Selected.Number);
        string warning = preview.LastCharacter ? " This leaves the roster empty." : "";
        SetEdit(new($"Delete {slot.Name} from slot {slot.Number}.{warning} ERSM has no undo.",
            path => editor.ExportDeletion(preview, path, confirmed: true),
            () => editor.ApplyDeletion(preview, confirmed: true)), $"Delete Steam slot {slot.Number}");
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
        SetEdit(null);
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
        string summary = a.Empty ? $"Move {b.Name} to slot {a.Number}."
            : b.Empty ? $"Move {a.Name} to slot {b.Number}."
            : $"Swap slot {a.Number} ({a.Name}) with slot {b.Number} ({b.Name}).";
        SetEdit(new(summary,
            path => editor.ExportSwap(swap, path, confirmed: true),
            () => editor.ApplySwap(swap, confirmed: true)));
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
        SetEdit(null);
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
        string name = preview.Incoming.Character!.Name;
        SetEdit(new(slot.Empty ? $"Import {name} into slot {slot.Number}."
                : $"Replace {slot.Name} in slot {slot.Number} with {name}. ERSM has no undo.",
            path => editor.ExportCharacter(preview, target, path, confirmed: true, replace: !slot.Empty),
            () => editor.ApplyCharacter(preview, target, confirmed: true, replace: !slot.Empty)),
            slot.Empty ? null : $"Replace Steam slot {slot.Number}");
        CurrentName.Text = slot.Name;
        CurrentStats.Text = slot.Empty ? "—" : Stats(slot);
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
        if (!Ready || _edit is not { } edit || DestinationPath == null) return;
        RefreshRequired = true;
        bool accountConfirmed = ConfirmAccount.IsChecked == true;
        await SaveAsync(() => edit.Apply(accountConfirmed), $"Saved and verified {_saveFileName}.");
    }

    private async Task SaveAsync(Action write, string success)
    {
        Panel.IsEnabled = false;
        Status.Text = "Verifying the edited save…";
        try
        {
            await Task.Run(write);
            ResultMessage = success;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ConfirmAccount.IsChecked = false;
            if (!RefreshRequired)
            {
                Status.Text = $"Export failed. {ex.Message}";
                return;
            }
            Status.Text = $"Steam edit could not be verified. {ex.Message} Close to reload the roster.";
        }
        finally
        {
            Panel.IsEnabled = true;
            UpdateActions();
        }
        if (ResultMessage != null)
        {
            Close();
            return;
        }
        // Reopen the roster before retrying any in-place edit, including an uncertain replacement.
        SetEdit(null);
        CharacterFields.IsEnabled = CopySourcePanel.IsEnabled = CopyPickers.IsEnabled = FirstSlot.IsEnabled = Targets.IsEnabled = false;
        Cancel.Content = "Close";
    }
}
