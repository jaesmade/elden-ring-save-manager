using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Ersm.Desktop;

public partial class MainWindow
{
    private readonly DispatcherTimer _dragScroll = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private Point _dragStart;
    private ContentPresenter? _dragSource;
    private ContentPresenter? _dragTarget;

    private ContentPresenter? SlotAt(Point point)
    {
        if (!new Rect(RosterScroll.RenderSize).Contains(point)
            || VisualTreeHelper.HitTest(RosterScroll, point) is not { } hit) return null;
        return ItemsControl.ContainerFromElement(RosterRows, hit.VisualHit) as ContentPresenter;
    }

    // Let the row buttons handle clicks before the event reaches the roster.
    private void StartSlotDrag(object sender, MouseButtonEventArgs e)
    {
        if (_loading || Profiles.SelectedItem is not SaveView { CanSwap: true }) return;
        _dragStart = e.GetPosition(RosterScroll);
        var source = SlotAt(_dragStart);
        if (source?.Content is not SlotView { Empty: false } || !RosterRows.CaptureMouse()) return;
        _dragSource = source;
        e.Handled = true;
    }

    private void MoveSlotDrag(object sender, MouseEventArgs e)
    {
        if (_dragSource == null) return;
        if (e.LeftButton != MouseButtonState.Pressed) CancelSlotDrag();
        else UpdateSlotDrag(e.GetPosition(RosterScroll));
    }

    private SlotView? UpdateSlotDrag(Point point)
    {
        if (_dragSource?.Content is not SlotView source) return null;
        bool starting = DragBadge.Visibility != Visibility.Visible;
        if (starting)
        {
            var delta = point - _dragStart;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return null;
            _dragSource.Tag = "Source";
            DragBadge.Visibility = Visibility.Visible;
            RosterRows.Cursor = Cursors.SizeAll;
            if (RosterScroll.ScrollableHeight > 0) _dragScroll.Start();
        }

        var row = SlotAt(point);
        if (row == _dragSource) row = null;
        var target = row?.Content as SlotView;
        if (starting || row != _dragTarget)
        {
            if (_dragTarget != null) _dragTarget.Tag = null;
            _dragTarget = row;
            if (row != null) row.Tag = "Target";
            DragLabel.Text = target == null ? $"{source.Number}   {source.Name}"
                : $"{source.Number}   {source.Name}   ⇄   {target.Number}   {target.Name}";
            DragBadge.Measure(RosterScroll.RenderSize);
        }
        double maxLeft = Math.Max(0, RosterScroll.ActualWidth - DragBadge.DesiredSize.Width);
        Canvas.SetLeft(DragBadge, Math.Clamp(point.X + 12, 0, maxLeft));
        Canvas.SetTop(DragBadge, point.Y < 50 ? point.Y + 16 : point.Y - DragBadge.DesiredSize.Height - 12);
        return target;
    }

    private void ScrollDuringDrag(Point point)
    {
        if (_dragSource == null || !new Rect(RosterScroll.RenderSize).Contains(point)) return;
        // Keep the same rows per second when the action buttons wrap on narrow windows.
        double distance = _dragSource.ActualHeight / 4;
        double step = point.Y < 24 ? -distance : point.Y > RosterScroll.ActualHeight - 24 ? distance : 0;
        double offset = Math.Clamp(RosterScroll.VerticalOffset + step, 0, RosterScroll.ScrollableHeight);
        if (offset == RosterScroll.VerticalOffset) return;
        RosterScroll.ScrollToVerticalOffset(offset);
        RosterScroll.UpdateLayout();
        UpdateSlotDrag(point);
    }

    private void DropSlot(object sender, MouseButtonEventArgs e)
    {
        if (_dragSource?.Content is not SlotView source) return;
        e.Handled = true;
        var target = UpdateSlotDrag(e.GetPosition(RosterScroll));
        CancelSlotDrag();
        if (target == null || _loading || Profiles.SelectedItem is not SaveView { FolderId: ulong id, CanSwap: true } view) return;
        new TransferWindow(_monitors[id].Store, view, source.Slot.Number, target.Slot.Number) { Owner = this }.ShowDialog();
    }

    private void SlotCaptureLost(object sender, MouseEventArgs e) => CancelSlotDrag();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (_dragSource != null && e.Key == Key.Escape)
        {
            CancelSlotDrag();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private void CancelSlotDrag()
    {
        if (_dragSource == null) return;
        _dragScroll.Stop();
        _dragSource.Tag = null;
        if (_dragTarget != null) _dragTarget.Tag = null;
        _dragSource = _dragTarget = null;
        DragBadge.Visibility = Visibility.Collapsed;
        RosterRows.Cursor = null;
        RosterRows.ReleaseMouseCapture();
    }
}
