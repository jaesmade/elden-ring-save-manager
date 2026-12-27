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

internal static class InventorySmoke
{
    [STAThread]
    private static void Main()
    {
#pragma warning disable WPF0001
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
#pragma warning restore WPF0001
        const ulong owner = 76561198000000001;
        var root = Directory.CreateTempSubdirectory("ersm-inventory-");
        try
        {
            string empty = Path.Combine(root.FullName, "empty.sl2");
            string start = Path.Combine(root.FullName, "start.sl2");
            new SampleSave(owner).Write(empty);
            var view = SaveView.Load(empty);
            var template = CreationTemplate.NativeStarts(owner).First(t => t.Options.Keepsake == "Boiled Prawn");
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
        var launch = (Button)window.FindName("EditInventory");
        var summary = (TextBlock)window.FindName("InventorySummary");
        var export = (Button)window.FindName("Export");
        string initial = summary.Text;
        if (!launch.IsVisible || !launch.IsEnabled || export.IsEnabled)
            throw new InvalidOperationException("Expected editable inventory and a clean character draft.");

        void Edit(Action<InventoryWindow> check)
        {
            // Run inside ShowDialog's dispatcher loop. Close even if an assertion fails.
            var operation = window.Dispatcher.InvokeAsync(() =>
            {
                var dialog = Application.Current.Windows.OfType<InventoryWindow>().Single();
                try { check(dialog); }
                finally { if (dialog.IsVisible) dialog.Close(); }
            }, DispatcherPriority.ContextIdle);
            Click(launch);
            if (!operation.Task.IsCompleted) throw new InvalidOperationException("Inventory dialog did not open.");
            operation.Task.GetAwaiter().GetResult();
        }

        Edit(dialog =>
        {
            var rows = (ListBox)dialog.FindName("Rows");
            var apply = (Button)dialog.FindName("Apply");
            var amount = Children<TextBox>(rows).Single();
            if (amount.Text != "5" || RowButton(rows, "Remove").IsEnabled || apply.IsEnabled)
                throw new InvalidOperationException("Expected a linked Boiled Prawn stack.");
            foreach (var value in new[] { "0", "100", "", "-1", "3.5", "abc" })
            {
                amount.Text = value;
                if (apply.IsEnabled) throw new InvalidOperationException($"Accepted invalid quantity {value}.");
            }
            Click(RowButton(rows, "Max"));
            if (amount.Text != "99" || !apply.IsEnabled) throw new InvalidOperationException("Max failed.");
            dialog.DialogResult = false;
        });
        if (summary.Text != initial || export.IsEnabled)
            throw new InvalidOperationException("Cancelled changes reached the parent draft.");

        Edit(dialog =>
        {
            var rows = (ListBox)dialog.FindName("Rows");
            var mode = (ComboBox)dialog.FindName("Mode");
            var search = (TextBox)dialog.FindName("Search");
            var location = (ComboBox)dialog.FindName("Location");
            var apply = (Button)dialog.FindName("Apply");
            Children<TextBox>(rows).Single().Text = "7";
            mode.SelectedIndex = 1;
            location.SelectedIndex = 1;
            search.Text = "rune arc";
            dialog.UpdateLayout();
            Click(RowButton(rows, "Add 1"));
            var amount = Children<TextBox>(rows).Single();
            if (amount.Text != "1") throw new InvalidOperationException("Adding a carried item failed.");
            amount.Text = "100";
            search.Text = "missing item";
            if (apply.IsEnabled || rows.Items.Count != 0)
                throw new InvalidOperationException("Filtering hid an invalid stack from validation.");
            search.Text = "rune arc";
            dialog.UpdateLayout();
            Children<TextBox>(rows).Single().Text = "3";
            location.SelectedIndex = 2;
            dialog.UpdateLayout();
            Click(RowButton(rows, "Max"));
            mode.SelectedIndex = 0;
            if (rows.Items.Count != 1) throw new InvalidOperationException("Pending storage addition missing from My items.");
            mode.SelectedIndex = 2;
            dialog.UpdateLayout();
            if (search.Text != "" || location.SelectedIndex != 0 || rows.Items.Count != 3 || !apply.IsEnabled)
                throw new InvalidOperationException("Review did not preserve all three changes.");
            Click(apply);
            var edits = dialog.Draft.Inventory;
            if (dialog.DialogResult != true || dialog.Draft.InventoryChanges != 3
                || edits.Single(s => s.Item.Id == 830).Quantity != 7
                || edits.Single(s => s.Item.Id == 190 && !s.Stored).Quantity != 3
                || edits.Single(s => s.Item.Id == 190 && s.Stored).Quantity != 600)
                throw new InvalidOperationException("Inventory changes did not reach the draft.");
        });
        if (summary.Text == initial || !export.IsEnabled)
            throw new InvalidOperationException("Inventory changes missing from character review.");
        ((TextBox)window.FindName("RuneAmount")).Text = "1000";
        Edit(dialog =>
        {
            if (dialog.Draft.InventoryChanges != 3) throw new InvalidOperationException("Rune edit lost inventory.");
            var rows = (ListBox)dialog.FindName("Rows");
            ((TextBox)dialog.FindName("Search")).Text = "rune arc";
            ((ComboBox)dialog.FindName("Location")).SelectedIndex = 1;
            dialog.UpdateLayout();
            Click(RowButton(rows, "Remove"));
            if (Children<TextBox>(rows).Single().Text != "0")
                throw new InvalidOperationException("An unlinked stack could not be removed.");
            Click((Button)dialog.FindName("ResetItems"));
            Click((Button)dialog.FindName("Apply"));
            if (dialog.Draft.InventoryChanges != 0) throw new InvalidOperationException("Inventory reset failed.");
        });
        if (!export.IsEnabled || summary.Text != initial)
            throw new InvalidOperationException("Resetting inventory changed the rune draft.");
        Click((Button)window.FindName("ResetRunes"));
        if (export.IsEnabled) throw new InvalidOperationException("Reset left a pending edit.");
        window.Close();
        Console.WriteLine("Inventory validation, cancellation, filtering, additions, review and combined edits passed.");
    }

    private static Button RowButton(ListBox rows, string name) =>
        Children<Button>(rows).Single(b => b.IsVisible && Equals(b.Content, name));

    private static void Click(Button button)
    {
        if (!button.IsEnabled) throw new InvalidOperationException($"{button.Content} is disabled.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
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
