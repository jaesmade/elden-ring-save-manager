using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
    private bool _graceExport;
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
        Apply.IsEnabled = Ready && DestinationPath != null && !_graceExport;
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
        Height = Math.Min(650, SystemParameters.WorkArea.Height);
        Heading.Text = $"Edit character   ·   Slot {slot.Number}";
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = Visibility.Collapsed;
        CharacterFields.Visibility = Visibility.Visible;
        string originalNotice = Notice.Text;
        if (preview.OriginalStats is { } stats && preview.OriginalRunes.HasValue)
        {
            Width = Math.Min(1040, SystemParameters.WorkArea.Width);
            Height = Math.Min(780, SystemParameters.WorkArea.Height);
            StatEditor.Visibility = Visibility.Visible;
            StatEditor.Initialize(stats);
            StatEditor.Changed += UpdateDraft;
            SizeChanged += (_, _) =>
            {
                bool narrow = ActualWidth < 950;
                DockPanel.SetDock(StatEditor, narrow ? Dock.Top : Dock.Right);
                StatEditor.Margin = narrow ? new Thickness(0, 0, 0, 14) : new Thickness(18, 0, 0, 0);
            };
        }
        else
        {
            StatsIssue.Visibility = Visibility.Visible;
            StatsIssue.Text = "Attribute editing is unavailable. The class, stats or rune data could not be verified.";
        }
        CurrentTitle.Text = "CURRENT";
        IncomingTitle.Text = "PROPOSED";
        CurrentName.Text = slot.Name;
        CurrentStats.Text = IncomingStats.Text = Stats(slot);
        RuneMode.ItemsSource = new[] { "Set balance", "Add runes" };
        RuneMode.SelectedIndex = 0;
        RuneFields.IsEnabled = preview.OriginalRunes.HasValue;
        if (preview.OriginalRunes is { } saved)
        {
            CurrentDetail.Text = Describe(saved, preview.OriginalStats);
            RuneLimit.Text = $"Maximum {RuneBalance.MaxHeld:N0}";
            RuneAmount.Text = saved.Held.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            CurrentDetail.Visibility = IncomingDetail.Visibility = Visibility.Collapsed;
            RuneHint.Text = "This character’s rune data could not be verified. You can still change the name.";
        }
        EditedName.Text = slot.Name;
        EditedName.TextChanged += (_, _) => UpdateDraft();
        RuneAmount.TextChanged += (_, _) => UpdateDraft();
        RuneMode.SelectionChanged += (_, _) => ResetAmount();
        ResetRunes.Click += (_, _) => ResetAmount();
        EditInventory.IsEnabled = preview.InventoryError == null;
        EditInventory.Click += (_, _) =>
        {
            var inventory = new InventoryWindow(preview) { Owner = this };
            if (inventory.ShowDialog() != true) return;
            preview = inventory.Draft;
            UpdateDraft();
        };
        EditEquipment.IsEnabled = preview.Equipment.Error == null;
        EditSpells.IsEnabled = preview.SpellError == null;
        EditSpirits.IsEnabled = preview.InventoryError == null;
        EditGraces.Click += (_, _) =>
        {
            var graces = new GraceWindow(preview) { Owner = this };
            if (graces.ShowDialog() != true) return;
            preview = graces.Draft;
            UpdateDraft();
        };
        EditSpirits.Click += (_, _) =>
        {
            var spirits = new SpiritWindow(preview) { Owner = this };
            if (spirits.ShowDialog() != true) return;
            preview = spirits.Draft;
            UpdateDraft();
        };
        EditSpells.Click += (_, _) =>
        {
            var spells = new SpellWindow(preview) { Owner = this };
            if (spells.ShowDialog() != true) return;
            preview = spells.Draft;
            UpdateDraft();
        };
        EditEquipment.Click += (_, _) =>
        {
            var equipment = new EquipmentWindow(preview) { Owner = this };
            if (equipment.ShowDialog() != true) return;
            preview = equipment.Draft;
            UpdateDraft();
        };
        ResetName.Click += (_, _) =>
        {
            EditedName.Text = slot.Name;
            EditedName.Focus();
            EditedName.SelectAll();
        };
        Loaded += (_, _) => { EditedName.Focus(); EditedName.SelectAll(); };
        UpdateDraft();

        static string Describe(RuneBalance balance, CharacterStats? stats)
        {
            string runes = $"Held runes   {balance.Held:N0}\nLifetime earned   {balance.Lifetime:N0}";
            if (stats == null) return runes;
            return $"{runes}\n\nHP   {Bar(stats.Hp)}\nFP   {Bar(stats.Fp)}\nStamina   {Bar(stats.Stamina)}";
            static string Bar(Vital value) => $"{value.Current:N0} / {value.Maximum:N0}";
        }

        void ResetAmount()
        {
            if (preview.OriginalRunes is not { } original) return;
            RuneAmount.Text = (RuneMode.SelectedIndex == 1 ? 0u : original.Held).ToString(CultureInfo.InvariantCulture);
            UpdateDraft();
            RuneAmount.Focus();
            RuneAmount.SelectAll();
        }

        void UpdateDraft()
        {
            string name = EditedName.Text;
            string? error = CharacterDraft.NameError(name);
            NameLength.Text = $"{name.Length} / 16 UTF-16 units";
            NameLength.SetResourceReference(ForegroundProperty, error == null ? "Muted" : "Warning");
            ResetName.IsEnabled = name != slot.Name;
            IncomingName.Text = error == null ? name : "—";
            InventorySummary.Text = preview.InventoryError ?? (preview.InventoryChanges switch
            {
                0 => "Add or edit carried and stored goods",
                1 => "1 stack changed",
                int n => $"{n} stacks changed"
            });
            InventorySummary.SetResourceReference(ForegroundProperty, preview.InventoryError != null
                ? "Warning" : preview.InventoryChanges > 0 ? "Gold" : "Muted");
            var gear = preview.Equipment;
            EquipmentSummary.Text = gear.Error ?? (gear.Changes switch
            {
                0 => "Edit weapons, armor, Ashes of War or talismans",
                1 => "1 item changed",
                int n => $"{n} items changed"
            });
            EquipmentSummary.SetResourceReference(ForegroundProperty, gear.Error != null
                ? "Warning" : gear.Changes > 0 ? "Gold" : "Muted");
            SpellSummary.Text = preview.SpellError ?? (preview.SpellsChanged
                ? $"{preview.SpellChanges} inventory edits   ·   Memory {preview.MemoryUsed}/{preview.MemoryCapacity}   ·   Legendary {preview.LegendarySpellCount}/7"
                : "Edit sorceries, incantations and memory slots");
            SpellSummary.SetResourceReference(ForegroundProperty, preview.SpellError != null
                ? "Warning" : preview.SpellsChanged ? "Gold" : "Muted");
            SpiritSummary.Text = preview.InventoryError ?? (preview.SpiritChanges != 0
                ? $"{preview.SpiritChanges} {(preview.SpiritChanges == 1 ? "change" : "changes")}   ·   Legendary {preview.SavedLegendarySpiritCount} → {preview.LegendarySpiritCount}/6"
                : "Add summons or change levels up to +10");
            SpiritSummary.SetResourceReference(ForegroundProperty, preview.InventoryError != null
                ? "Warning" : preview.SpiritChanges > 0 ? "Gold" : "Muted");
            _graceExport = preview.PendingGraces.Count != 0;
            GraceSummary.Text = _graceExport ? $"{preview.PendingGraces.Count} selected · Export only"
                : $"{preview.Graces.Count(g => g.Unlocked)} of {preview.Graces.Count} unlocked";
            GraceSummary.SetResourceReference(ForegroundProperty, _graceExport ? "Gold" : "Muted");
            Notice.Text = _graceExport ? "Grace unlocks require an export. Check travel and progression offline before using the copy."
                : preview.SpiritChanges > 0 || preview.SpellsChanged || preview.InventoryChanges > 0 || gear.Changes > 0
                ? $"These edits are awaiting in-game verification. Test an export offline first. {originalNotice}"
                : originalNotice;
            var draft = preview;
            string? runeError = null;
            if (preview.OriginalRunes.HasValue)
            {
                if (!uint.TryParse(RuneAmount.Text, NumberStyles.None, CultureInfo.InvariantCulture, out uint amount))
                    runeError = "Enter a whole number of runes using digits only.";
                else
                {
                    try { draft = RuneMode.SelectedIndex == 1 ? preview.WithAddedRunes(amount) : preview.WithHeldRunes(amount); }
                    catch (InvalidDataException ex) { runeError = ex.Message; }
                }
                ResetRunes.IsEnabled = runeError != null || draft.RunesChanged;
                RuneLimit.SetResourceReference(ForegroundProperty, runeError == null ? "Muted" : "Warning");
            }
            string? statsError = StatEditor.Error;
            if (StatEditor.Attributes is { } allocation && allocation.Error(preview.OriginalStats!.Origin) == null)
            {
                try { draft = draft.WithAttributes(allocation); }
                catch (InvalidDataException ex) { statsError = ex.Message; }
            }
            IncomingStats.Text = Stats(new SlotView(draft.Proposed));
            if (preview.OriginalRunes.HasValue)
                RuneHint.Text = draft.Proposed.Character!.Level > preview.Original.Character!.Level
                    ? "Lifetime earnings include the minimum cost of the proposed level. Your held balance is separate."
                    : "Gains increase lifetime earnings. Spending leaves lifetime earnings unchanged.";
            IncomingDetail.Text = runeError == null && draft.ProposedRunes is { } runes
                ? Describe(runes, draft.ProposedStats) : "—";
            if (error != null || runeError != null || statsError != null || (name == slot.Name && !draft.HasChanges))
            {
                SetEdit(null);
                Status.Text = error ?? runeError ?? statsError ?? "Change a value to review the edit.";
                return;
            }
            if (name != slot.Name) draft = draft.WithName(name);
            string summary = draft.NameChanged ? $"Rename {slot.Name} to {name} in slot {slot.Number}." : $"Slot {slot.Number} · {name}";
            if (draft.OriginalStats?.Attributes != draft.ProposedStats?.Attributes)
            {
                summary += draft.Original.Character!.Level == draft.Proposed.Character!.Level
                    ? $"   Reallocate attributes at level {slot.Level}."
                    : $"   Level {slot.Level} → {draft.Proposed.Character.Level}";
                if (draft.ProposedRunes!.Value.Lifetime > draft.OriginalRunes!.Value.Lifetime)
                    summary += $"   Lifetime earned → {draft.ProposedRunes.Value.Lifetime:N0}";
            }
            if (draft.OriginalRunes?.Held != draft.ProposedRunes?.Held)
                summary += $"   Held runes {draft.OriginalRunes!.Value.Held:N0} → {draft.ProposedRunes!.Value.Held:N0}";
            if (draft.InventoryChanges > 0) summary += $"   Inventory · {InventorySummary.Text}";
            if (draft.SpellsChanged) summary += $"   Spells · {SpellSummary.Text}";
            if (draft.SpiritChanges > 0) summary += $"   Spirit Ashes · {SpiritSummary.Text}";
            if (_graceExport) summary += $"   Sites of Grace · {GraceSummary.Text}";
            if (gear.Changes > 0) summary += $"   Equipment · {EquipmentSummary.Text}";
            if (gear.LegendaryCount > gear.SavedLegendaryCount)
                summary += $"   Legendary armaments {gear.SavedLegendaryCount} → {gear.LegendaryCount}/9";
            if (gear.LegendaryTalismanCount > gear.SavedLegendaryTalismanCount)
                summary += $"   Legendary talismans {gear.SavedLegendaryTalismanCount} → {gear.LegendaryTalismanCount}/8";
            if (gear.Peak > gear.SavedPeak) summary += $"   Matchmaking weapon level {gear.SavedPeak} → {gear.Peak}";
            SetEdit(new(summary,
                path => editor.ExportCharacterEdit(draft, path, confirmed: true),
                () => editor.ApplyCharacterEdit(draft, confirmed: true)),
                _graceExport ? "Export only" : draft.RunesChanged || draft.StatsChanged || draft.InventoryChanges > 0 || gear.Changes > 0
                    || draft.SpellsChanged || draft.SpiritChanges > 0
                    ? $"Update Steam slot {slot.Number}" : $"Rename in Steam slot {slot.Number}");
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
