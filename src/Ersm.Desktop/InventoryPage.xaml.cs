using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class InventoryPage : EditorPage
{
    private sealed class Row(InventoryStack stack, Action update) : INotifyPropertyChanged
    {
        public InventoryStack Stack => stack;
        public string Place => stack.Stored ? "Storage" : "Carried";
        public string Label => $"{stack.Item.Name} · {Place}";
        public string Detail => $"{stack.Item.Category} · #{stack.Item.Id}";
        public bool Available => stack.OriginalQuantity == 0 && stack.Quantity == 0;
        public bool Owned => !Available;
        public int Minimum => stack.CanRemove ? 0 : 1;
        public string Range => $"Enter a whole number from {Minimum} to {stack.Limit}.";
        public string Text
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                PropertyChanged?.Invoke(this, new(null));
                update();
            }
        } = stack.Quantity.ToString(CultureInfo.InvariantCulture);
        public int Value => int.TryParse(Text, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : -1;
        public bool Valid => Value >= Minimum && Value <= stack.Limit;
        public bool Changed => Value != stack.OriginalQuantity;
        public bool CanRemove => stack.CanRemove && Value != 0;
        public bool CanFill => Value != stack.Limit;
        public bool CanAdd => Valid && Value < stack.Limit;
        public string Change => !Valid ? "Invalid" : !Changed ? (stack.CanRemove ? "" : "Linked")
            : Value == 0 ? "Remove" : stack.OriginalQuantity == 0 ? "Add" : "Edit";
        public void Set(int value) => Text = value.ToString(CultureInfo.InvariantCulture);
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly Row[] _rows;
    private bool _resetting;

    public InventoryPage(CharacterEditPreview preview)
    {
        InitializeComponent();
        Draft = preview;
        Character.Text = $"Slot {preview.Proposed.Number:00}  ·  {preview.Proposed.Character!.Name}";
        _rows = preview.Inventory.Concat(preview.AvailableItems)
            .OrderBy(s => s.Item.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Stored)
            .Select(s => new Row(s, UpdateSummary)).ToArray();
        if (preview.Inventory.Count == 0) Mode.SelectedIndex = 1;
        Mode.SelectionChanged += (_, _) =>
        {
            // Enter review with every pending stack visible, even after a narrow search.
            if (Mode.SelectedIndex == 2)
            {
                Search.Clear();
                Location.SelectedIndex = 0;
            }
            Filter();
        };
        Location.SelectionChanged += (_, _) => Filter();
        Search.TextChanged += (_, _) => Filter();
        Filter();
        UpdateSummary();
    }

    private void Filter()
    {
        string query = Search.Text.Trim();
        var visible = _rows.Where(r => Mode.SelectedIndex switch
            {
                1 => r.Available,
                2 => r.Changed,
                _ => r.Owned || r.Changed
            })
            .Where(r => Location.SelectedIndex == 0 || r.Stack.Stored == (Location.SelectedIndex == 2))
            .Where(r => r.Stack.Item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || r.Detail.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Rows.ItemsSource = visible;
        if (visible.Length > 0) Rows.ScrollIntoView(visible[0]);
        Count.Text = visible.Length == 1 ? "1 STACK" : $"{visible.Length} STACKS";
        Empty.Visibility = visible.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = query.Length != 0 || Location.SelectedIndex != 0
            ? "No matching stacks. Try a different search or location."
            : Mode.SelectedIndex switch
            {
                1 => "No supported items are available to add.",
                2 => "No changes to review.",
                _ => "No supported items in this inventory. Choose Add items to browse available goods."
            };
    }

    private void UpdateSummary()
    {
        if (_resetting) return;
        var invalid = _rows.FirstOrDefault(r => !r.Valid);
        int changes = _rows.Count(r => r.Changed);
        ResetItems.IsEnabled = changes > 0;
        Apply.IsEnabled = invalid == null && _rows.Any(r => r.Value != r.Stack.Quantity);
        NotifyDraft();
        Feedback.SetResourceReference(TextBlock.ForegroundProperty, invalid != null ? "Warning" : changes > 0 ? "Gold" : "Muted");
        Feedback.Text = invalid != null ? $"{invalid.Label} — {invalid.Range}" : changes switch
        {
            0 => "No inventory changes",
            1 => "1 stack changed across all views",
            _ => $"{changes} stacks changed across all views"
        };
    }

    private void ResetAll(object sender, RoutedEventArgs e)
    {
        _resetting = true;
        try
        {
            foreach (var row in _rows) row.Set(row.Stack.OriginalQuantity);
        }
        finally { _resetting = false; }
        UpdateSummary();
        Filter();
    }

    private void ResetOne(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Row row }) row.Set(row.Stack.OriginalQuantity);
        if (Mode.SelectedIndex == 2) Filter();
    }

    private void RemoveOne(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Row { CanRemove: true } row }) row.Set(0);
    }

    private void FillOne(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Row row }) row.Set(row.Stack.Limit);
    }

    private void AddOne(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Row { CanAdd: true } row }) row.Set(row.Value + 1);
    }

    private void HandleKeys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Search.Focus();
            Search.SelectAll();
            e.Handled = true;
        }
        if (e.Key == Key.Enter && Search.IsKeyboardFocused) e.Handled = true;
    }

    internal int ChangeCount => _rows.Count(r => r.Changed);
    internal override bool HasInvalidInput => _rows.Any(r => !r.Valid);

    internal override bool TryStage()
    {
        if (!Apply.IsEnabled) return !HasInvalidInput;
        try
        {
            var draft = Draft;
            // Free slots before attempting additions. Keep the incoming draft intact on failure.
            foreach (var row in _rows.Where(r => r.Value != r.Stack.Quantity).OrderBy(r => r.Value != 0))
                draft = draft.WithItemQuantity(row.Stack.Item.Id, row.Stack.Stored, row.Value);
            Draft = draft;
            return true;
        }
        catch (InvalidDataException error)
        {
            Feedback.SetResourceReference(TextBlock.ForegroundProperty, "Warning");
            Feedback.Text = error.Message;
            return false;
        }
    }
}
