#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:project ../src/Ersm.Desktop/Ersm.Desktop.csproj
#:project Ersm.Core.Tests/Ersm.Core.Tests.csproj

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Ersm.Core;
using Ersm.Core.Tests;
using Ersm.Desktop;

internal static class AttributeSmoke
{
    [STAThread]
    private static void Main()
    {
#pragma warning disable WPF0001
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
#pragma warning restore WPF0001
        const ulong owner = 76561198000000001;
        var root = Directory.CreateTempSubdirectory("ersm-stats-");
        try
        {
            string empty = Path.Combine(root.FullName, "empty.sl2");
            string start = Path.Combine(root.FullName, "start.sl2");
            new SampleSave(owner).Write(empty);
            var view = SaveView.Load(empty);
            var template = CreationTemplate.NativeStarts(owner).First();
            var draft = view.Editor.PreviewCreation(view.Sha256!, 1, template, "Aria");
            view.Editor.ExportCreation(draft, start, true);
            view = SaveView.Load(start);
            var preview = view.Editor.PreviewCharacterEdit(view.Sha256!, 1);
            Check(new TransferWindow(view.Editor, preview));
        }
        finally
        {
            root.Delete(recursive: true);
            app.Shutdown();
        }
    }

    private static void Check(TransferWindow window)
    {
        window.ShowActivated = window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -10000;
        window.Show();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        ((Button)window.FindName("EditAttributes")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        var editor = (AttributeEditor)window.FindName("StatEditor");
        var target = (TextBox)editor.FindName("TargetLevel");
        var spread = (Button)editor.FindName("Spread");
        var reset = (Button)editor.FindName("ResetStats");
        var export = (Button)window.FindName("Export");
        var level = (TextBlock)window.FindName("IncomingStats");
        var detail = (TextBlock)window.FindName("IncomingDetail");
        var rows = (ItemsControl)editor.FindName("Rows");
        var boxes = Children<TextBox>(rows).ToArray();
        if (!editor.IsVisible || boxes.Length != 8 || boxes[0].Text != "15" || export.IsEnabled)
            throw new InvalidOperationException("Expected eight Vagabond attributes and a clean draft.");

        foreach (string value in new[] { "14", "100", "", "1.5", "-1", "abc" })
        {
            boxes[0].Text = value;
            if (export.IsEnabled || editor.Error == null) throw new InvalidOperationException("Accepted invalid Vigor.");
        }
        boxes[0].Text = "16";
        if (!export.IsEnabled || !level.Text.Contains("10") || !detail.Text.Contains("547 / 547"))
            throw new InvalidOperationException("Vigor did not update level and HP.");
        Children<Button>(rows).First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (export.IsEnabled || boxes[0].Text != "15") throw new InvalidOperationException("Row reset failed.");
        target.Text = "714";
        if (export.IsEnabled || spread.IsEnabled) throw new InvalidOperationException("Accepted target over 713.");
        target.Text = "49";
        if (export.IsEnabled || !spread.IsEnabled) throw new InvalidOperationException("Missing allocation check.");
        spread.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!export.IsEnabled || !level.Text.Contains("49") || boxes[0].Text != "20")
            throw new InvalidOperationException("Level distribution failed.");
        ((TextBox)window.FindName("RuneAmount")).Text = "1000";
        if (!export.IsEnabled || !detail.Text.Contains($"{1000:N0}")) throw new InvalidOperationException("Combined edit failed.");
        window.Width = 720;
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        if (DockPanel.GetDock(editor) != Dock.Top || boxes.Any(b => !b.IsVisible || b.ActualWidth < 40))
            throw new InvalidOperationException("Narrow layout failed.");
        reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!export.IsEnabled || target.Text != "" || boxes[0].Text != "15")
            throw new InvalidOperationException("Reset stats changed the separate rune draft.");
        ((Button)window.FindName("ResetRunes")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (export.IsEnabled) throw new InvalidOperationException("Reset left an edit pending.");
        window.Close();
        Console.WriteLine("Attribute inputs, target allocation, review, validation, resets and narrow layout passed.");
    }

    private static IEnumerable<T> Children<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T item) yield return item;
            else foreach (var match in Children<T>(child)) yield return match;
        }
    }
}
