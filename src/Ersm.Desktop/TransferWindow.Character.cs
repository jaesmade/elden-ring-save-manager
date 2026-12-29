using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class TransferWindow
{
    public TransferWindow(SaveEditor editor, CharacterEditPreview preview) : this(editor, preview.Destination)
    {
        var slot = new SlotView(preview.Original);
        Title = "ERSM  •  Edit character";
        MinWidth = 830;
        MinHeight = 530;
        Width = Math.Min(1160, SystemParameters.WorkArea.Width);
        Height = Math.Min(820, SystemParameters.WorkArea.Height);
        Source.Text = $"Steam ID {editor.SteamId}   ·   SL2 v260   ·   {Path.GetFileName(preview.Destination)}";
        Source.ToolTip = preview.Destination;
        SlotPickers.Visibility = Visibility.Collapsed;
        CharacterFields.Visibility = Visibility.Visible;
        string originalNotice = Notice.Text;
        if (preview.OriginalStats is { } stats && preview.OriginalRunes.HasValue)
        {
            StatEditor.Initialize(stats);
            StatEditor.Changed += UpdateDraft;
        }
        else
        {
            StatsIssue.Visibility = Visibility.Visible;
            StatsIssue.Text = "Attribute editing is unavailable. The class, stats or rune data could not be verified.";
        }
        CurrentTitle.Text = "CURRENT";
        IncomingTitle.Text = "PROPOSED";
        CurrentName.Text = slot.Name;
        CurrentStats.Text = IncomingStats.Text = $"Level {slot.Level}";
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
        var pages = new Dictionary<Button, Func<CharacterEditPreview, EditorPage>>
        {
            [EditInventory] = draft => new InventoryPage(draft),
            [EditEquipment] = draft => new EquipmentPage(draft),
            [EditSpells] = draft => new SpellPage(draft),
            [EditSpirits] = draft => new SpiritPage(draft),
            [EditGraces] = draft => new GracePage(draft),
            [EditMaps] = draft => new MapPage(draft)
        };
        var filters = new Dictionary<Button, EditorPage.Filters>();
        var destinations = pages.Keys.Append(EditOverview).Append(EditAttributes).Append(ReviewDraft).ToArray();
        Button current = EditOverview;
        CharacterEditPreview reviewed = preview;
        bool invalid = false;

        CharacterBar.Visibility = Visibility.Visible;
        EditorMenu.ForCharacter(() => Navigate(ReviewDraft));
        Loaded += (_, _) =>
        {
            if (Owner is MainWindow main)
                EditorMenu.GameStatus.SetBinding(TextBlock.TextProperty, new Binding("Text") { Source = main.Actions.GameStatus });
            else EditorMenu.GameStatus.Text = "Offline editor";
        };
        Identity.Text = $"{slot.Name}   ·   Lv. {slot.Level}";
        PlayMinutes.Text = slot.Minutes;
        PlaySeconds.Text = slot.Seconds;
        FileLabel.Text = $"Slot {slot.Number}   ·   {(editor.CanApply ? "Steam" : "Local")}   ·   {Path.GetFileName(preview.Destination)}   ·   v260";
        FileLabel.ToolTip = preview.Destination;
        Back.Click += (_, _) => Close();
        Cancel.Content = "Back to characters";
        Cancel.IsCancel = false;
        Cancel.Click += (_, _) => Close();
        SetAvailable(EditAttributes, StatsIssue.Visibility == Visibility.Visible ? StatsIssue.Text : null);
        SetAvailable(EditInventory, preview.InventoryError);
        SetAvailable(EditEquipment, preview.Equipment.Error);
        SetAvailable(EditSpells, preview.SpellError);
        SetAvailable(EditSpirits, preview.InventoryError);
        EditMaps.IsEnabled = preview.Maps.Count > 0;
        EditMaps.ToolTip = EditMaps.IsEnabled ? "Reveal map fragments or clear fog in a copy." : "Unsupported map menu.";
        EditGraces.ToolTip = "Unlock available destinations in an exported copy.";
        foreach (var button in destinations) button.Click += (_, _) => Navigate(button);
        Tools.Click += (_, _) => Rail.Visibility = Rail.IsVisible ? Visibility.Collapsed : Visibility.Visible;
        SizeChanged += (_, _) => ArrangeNavigation();
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R)
            {
                Navigate(ReviewDraft);
                e.Handled = true;
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && ToolPage.Content is EditorPage tool)
            {
                tool.FocusSearch();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && Tools.IsVisible && Rail.IsVisible)
            {
                Rail.Visibility = Visibility.Collapsed;
                e.Handled = true;
            }
        };
        Closing += (_, e) =>
        {
            if (e.Cancel || ResultMessage != null || RefreshRequired ||
                (!invalid && !reviewed.HasChanges && ToolPage.Content is not EditorPage { Changed: true })) return;
            e.Cancel = MessageBox.Show(this, "Discard unsaved changes and return to the roster?",
                "Unsaved changes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes;
        };

        static void SetAvailable(Button button, string? reason)
        {
            button.IsEnabled = reason == null;
            button.ToolTip = reason;
        }

        void ArrangeNavigation()
        {
            bool narrow = ActualWidth < 966;
            Tools.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumn(Rail, narrow ? 1 : 0);
            Rail.HorizontalAlignment = HorizontalAlignment.Left;
            Rail.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            DockPanel.SetDock(StatEditor, ActualWidth < 1120 ? Dock.Top : Dock.Right);
            StatEditor.Margin = ActualWidth < 1120 ? new Thickness(0, 0, 0, 14) : new Thickness(18, 0, 0, 0);
        }

        void Navigate(Button target, bool cancel = false)
        {
            if (!Panel.IsEnabled || RefreshRequired) return;
            if (Tools.IsVisible) Rail.Visibility = Visibility.Collapsed;
            if (ToolPage.Content is EditorPage previous)
            {
                if (current == target) return;
                if (!cancel)
                {
                    if (!previous.TryStage()) return;
                    preview = previous.Draft;
                    filters[current] = previous.Remember();
                }
                ToolPage.Content = null;
            }

            current = target;
            foreach (var button in destinations) button.Tag = target == button ? "Current" : null;
            bool review = target == ReviewDraft;
            bool overview = target == EditOverview;
            bool attributes = target == EditAttributes;
            bool tool = pages.TryGetValue(target, out var create);
            Details.Visibility = tool ? Visibility.Collapsed : Visibility.Visible;
            ToolPage.Visibility = tool ? Visibility.Visible : Visibility.Collapsed;
            SaveActions.Visibility = ReviewRows.Visibility = review ? Visibility.Visible : Visibility.Collapsed;
            CategoryList.Visibility = CharacterFields.Visibility = overview ? Visibility.Visible : Visibility.Collapsed;
            StatEditor.Visibility = attributes ? Visibility.Visible : Visibility.Collapsed;
            Heading.Text = review ? "Review changes" : attributes ? "Attributes & level" : "Overview";
            DetailsScroll.ScrollToTop();
            UpdateDraft();
            if (create != null)
            {
                var page = create(preview);
                if (filters.TryGetValue(target, out var savedFilters)) page.Restore(savedFilters);
                page.Leave += accept => Navigate(accept ? ReviewDraft : EditOverview, !accept);
                page.ChangedDraft += RefreshCount;
                ToolPage.Content = page;
                RefreshCount();
            }
            else if (overview) EditedName.Focus();
            else if (attributes) StatEditor.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            else if (review)
            {
                ReviewRows.ItemsSource = invalid ? null : DescribeEdits(reviewed);
                if (invalid) Heading.Text = "Check your changes";
            }
        }

        void RefreshCount()
        {
            var active = ToolPage.Content as EditorPage;
            var d = active?.Draft ?? reviewed;
            int total = (reviewed.NameChanged ? 1 : 0) +
                (reviewed.OriginalRunes?.Held != reviewed.ProposedRunes?.Held ? 1 : 0) +
                (reviewed.OriginalStats is { } old && reviewed.ProposedStats is { } proposed
                    ? old.Attributes.Values().Zip(proposed.Attributes.Values()).Count(pair => pair.First != pair.Second) : 0) +
                (active is InventoryPage inventory ? inventory.ChangeCount : d.InventoryChanges) +
                d.Equipment.Changes + d.SpellChanges + (d.MemoryChanged ? 1 : 0) + d.SpiritChanges +
                (active is GracePage graces ? graces.ChangeCount : d.PendingGraces.Count) +
                (active is MapPage maps ? maps.ChangeCount : d.PendingMaps.Count);
            ReviewDraft.Content = invalid || active?.HasInvalidInput == true ? "Check changes" : $"Review changes ({total})";
        }
        ResetName.Click += (_, _) =>
        {
            EditedName.Text = slot.Name;
            EditedName.Focus();
            EditedName.SelectAll();
        };
        Loaded += (_, _) => { EditedName.Focus(); EditedName.SelectAll(); };
        Navigate(EditOverview);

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
            _worldExport = preview.RequiresWorldExport;
            GraceSummary.Text = _worldExport ? $"{preview.PendingGraces.Count} Graces · {preview.PendingMaps.Count} map edits · Export only"
                : $"{preview.Graces.Count(g => g.Unlocked)} of {preview.Graces.Count} unlocked";
            GraceSummary.SetResourceReference(ForegroundProperty, _worldExport ? "Gold" : "Muted");
            Notice.Text = _worldExport ? "World changes require an export. Check travel and progression offline before using the copy."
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
            IncomingStats.Text = $"Level {draft.Proposed.Character!.Level}";
            if (preview.OriginalRunes.HasValue)
                RuneHint.Text = draft.Proposed.Character!.Level > preview.Original.Character!.Level
                    ? "Lifetime earnings include the minimum cost of the proposed level. Your held balance is separate."
                    : "Gains increase lifetime earnings. Spending leaves lifetime earnings unchanged.";
            IncomingDetail.Text = runeError == null && draft.ProposedRunes is { } runes
                ? Describe(runes, draft.ProposedStats) : "—";
            invalid = error != null || runeError != null || statsError != null;
            DraftIssue.Visibility = invalid ? Visibility.Visible : Visibility.Collapsed;
            DraftIssue.Text = error != null || runeError != null ? $"Overview · {error ?? runeError}" : $"Attributes · {statsError}";
            if (error == null && name != slot.Name) draft = draft.WithName(name);
            reviewed = draft;
            RefreshCount();
            if (invalid || !draft.HasChanges)
            {
                SetEdit(null);
                Status.Text = error ?? runeError ?? statsError ?? "Change a value to review the edit.";
                return;
            }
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
            if (_worldExport) summary += $"   World progress · {GraceSummary.Text}";
            if (gear.Changes > 0) summary += $"   Equipment · {EquipmentSummary.Text}";
            if (gear.LegendaryCount > gear.SavedLegendaryCount)
                summary += $"   Legendary armaments {gear.SavedLegendaryCount} → {gear.LegendaryCount}/9";
            if (gear.LegendaryTalismanCount > gear.SavedLegendaryTalismanCount)
                summary += $"   Legendary talismans {gear.SavedLegendaryTalismanCount} → {gear.LegendaryTalismanCount}/8";
            if (gear.Peak > gear.SavedPeak) summary += $"   Matchmaking weapon level {gear.SavedPeak} → {gear.Peak}";
            SetEdit(new(summary,
                path => editor.ExportCharacterEdit(draft, path, confirmed: true),
                () => editor.ApplyCharacterEdit(draft, confirmed: true)),
                _worldExport ? "Export only" : draft.RunesChanged || draft.StatsChanged || draft.InventoryChanges > 0 || gear.Changes > 0
                    || draft.SpellsChanged || draft.SpiritChanges > 0
                    ? $"Update Steam slot {slot.Number}" : $"Rename in Steam slot {slot.Number}");
        }
    }

    private sealed record ReviewLine(string Group, string Change);

    private static IEnumerable<ReviewLine> DescribeEdits(CharacterEditPreview draft)
    {
        if (draft.NameChanged)
            yield return new("Name", $"{draft.Original.Character!.Name} → {draft.Proposed.Character!.Name}");
        if (draft.OriginalRunes?.Held != draft.ProposedRunes?.Held)
            yield return new("Runes", $"{draft.OriginalRunes!.Value.Held:N0} → {draft.ProposedRunes!.Value.Held:N0} held");
        if (draft.OriginalStats is { } old && draft.ProposedStats is { } proposed)
        {
            var before = old.Attributes.Values();
            var after = proposed.Attributes.Values();
            for (int i = 0; i < before.Length; i++)
                if (before[i] != after[i])
                    yield return new("Attributes", $"{CharacterAttributes.Names[i]}   {before[i]} → {after[i]}");
        }
        foreach (var item in draft.Inventory.Where(i => i.Quantity != i.OriginalQuantity))
            yield return new(item.Stored ? "Storage" : "Inventory", $"{item.Item.Name}   {item.OriginalQuantity} → {item.Quantity}");
        foreach (var piece in draft.Equipment.Pieces.Where(p => p.Changed))
            yield return new("Equipment", $"{piece.ChangeSummary} → {piece.Name} · {piece.Location}" +
                (piece.AshId == 0 ? "" : $" · {piece.AshName}"));
        if (draft.SpellChanges > 0)
            foreach (var spell in draft.SpellCatalog.Where(s => draft.SpellChange(s.Id) != 0))
                yield return new("Spells", $"{(draft.Owns(spell.Id) ? "Add" : "Remove")} {spell.Name}");
        if (draft.MemoryChanged)
            yield return new("Memorized", draft.Memorized.Count == 0 ? "Forget all spells" :
                string.Join(", ", draft.Memorized.Select((s, i) => s.Name + (i == draft.ActiveSpell ? " (active)" : ""))));
        foreach (var ash in draft.Spirits.Where(a => a.Changed))
            yield return new("Spirit Ashes", $"{ash.Ash.Name} · {(ash.Stored ? "Stored" : "Carried")}   {Level(ash.OriginalLevel)} → {Level(ash.Level)}");
        foreach (var map in draft.PendingMaps)
            yield return new(map.FogOnly ? "Clear fog" : "Map fragment + fog", $"{map.Name} · {map.Area}");
        foreach (var site in draft.PendingGraces)
            yield return new("Sites of Grace", $"Unlock {site.Name} · {site.Area}");

        static string Level(int? value) => value == null ? "—" : $"+{value}";
    }
}
