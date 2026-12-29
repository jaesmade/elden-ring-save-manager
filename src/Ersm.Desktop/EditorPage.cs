using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Ersm.Core;

namespace Ersm.Desktop;

// Pages are rebuilt from the shared draft when revisited. Keeping an old
// page's undo stack would let one tool overwrite changes made in another.
public class EditorPage : UserControl
{
    public CharacterEditPreview Draft { get; protected set; } = null!;
    internal virtual bool HasInvalidInput => false;
    internal virtual bool TryStage() => true;
    internal bool Changed => HasInvalidInput || ((Button)FindName("Apply")).IsEnabled;
    internal event Action? ChangedDraft;
    internal event Action<bool>? Leave;
    protected void NotifyDraft() => ChangedDraft?.Invoke();
    protected void CancelPage(object sender, RoutedEventArgs e) => Leave?.Invoke(false);
    protected void ReviewPage(object sender, RoutedEventArgs e) => Leave?.Invoke(true);

    internal void FocusSearch()
    {
        var search = (TextBox)FindName("Search");
        search.Focus();
        search.SelectAll();
    }

    // Use stable IDs rather than list indices. Equipping or removing an item
    // can change the order or make the previous selection disappear.
    private ListBox Results => (ListBox)(FindName("Catalog") ?? FindName("Pieces") ?? FindName("Rows"));
    private ScrollViewer? Scroller => VisualTreeHelper.GetChildrenCount(Results) == 0
        ? null : VisualTreeHelper.GetChild(Results, 0) is Border { Child: ScrollViewer scroll } ? scroll : null;

    internal sealed record Filters(string Query, Dictionary<string, int> Indices, object? Selection, double? Offset);
    internal Filters Remember()
    {
        var indices = new Dictionary<string, int>();
        foreach (string key in new[] { "Mode", "Location", "Area", "Filter", "View" })
            if (FindName(key) is ComboBox combo) indices[key] = combo.SelectedIndex;
        return new(((TextBox)FindName("Search")).Text, indices, Results.SelectedValue, Scroller?.VerticalOffset);
    }

    internal void Restore(Filters filters)
    {
        foreach (var (key, index) in filters.Indices)
            if (FindName(key) is ComboBox combo && index >= 0 && index < combo.Items.Count) combo.SelectedIndex = index;
        ((TextBox)FindName("Search")).Text = filters.Query;
        if (filters.Selection is { } selected)
        {
            var fallback = Results.SelectedItem;
            Results.SelectedValue = selected;
            if (Results.SelectedItem == null) Results.SelectedItem = fallback;
        }
        if (filters.Offset is double offset)
            Dispatcher.InvokeAsync(() => Scroller?.ScrollToVerticalOffset(offset), DispatcherPriority.ContextIdle);
    }
}
