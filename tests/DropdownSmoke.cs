#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:project ../src/Ersm.Desktop/Ersm.Desktop.csproj

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Ersm.Core;
using Ersm.Desktop;

internal static class DropdownSmoke
{
    [STAThread]
    private static void Main()
    {
#pragma warning disable WPF0001 // Match App.xaml without starting the save discovery window.
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
#pragma warning restore WPF0001
        const ulong owner = 76561198000000000;
        CheckSlider();
        Check(new CreationWindow(1, owner), "Origin", "Body", "Age", "Appearance", "Keepsake");

        var roster = new SaveRoster(owner, 260, [new(1, new Character("Test", 9, TimeSpan.Zero)), new(2, null)]);
        var view = new SaveView("test.sl2", null, default, roster, null);
        Check(new TransferWindow(view.Editor, view), "FirstSlot", "Targets");
        app.Shutdown();
    }

    private static void CheckSlider()
    {
        var row = new SliderRow("Test shape", 0, 255, 118, 73);
        var box = (TextBox)row.FindName("Number");
        var slider = (Slider)row.FindName("Scale");
        if (row.Value != 73 || slider.Value != 73) throw new InvalidOperationException("Draft value lost.");
        foreach (string text in new[] { "", "-1", "256", "5.3", "text" })
        {
            box.Text = text;
            if (row.Value != null) throw new InvalidOperationException($"Accepted {text}.");
        }
        box.Text = "0";
        if (row.Value != 0 || slider.Value != 0) throw new InvalidOperationException("Minimum failed.");
        slider.Value = 255;
        if (row.Value != 255 || box.Text != "255") throw new InvalidOperationException("Maximum failed.");
        row.Reset();
        if (row.Value != 118 || slider.Value != 118 || box.Text != "118")
            throw new InvalidOperationException("Reset failed.");
        Console.WriteLine("Slider, numeric input, validation and preset reset passed.");
    }

    private static void Check(Window window, params string[] names)
    {
        window.ShowActivated = window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -10000;
        window.Show();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

        foreach (string name in names)
        {
            var field = (ComboBox)window.FindName(name);
            if (name == "Keepsake" && field.Items.Count != 10)
                throw new InvalidOperationException("Expected all nine keepsakes and None on the default Vagabond.");
            // Click the text and the arrow. Return to the original class before testing its dependent options.
            foreach (double x in new[] { 12, field.ActualWidth - 14 })
            {
                Click(field, x);
                if (!field.IsDropDownOpen)
                    throw new InvalidOperationException($"{name} did not open at x={x}.");

                int index = field.SelectedIndex == 0 && field.Items.Count > 1 ? 1 : 0;
                var item = (ComboBoxItem)field.ItemContainerGenerator.ContainerFromIndex(index);
                if (!item.IsVisible) throw new InvalidOperationException($"{name} has no visible option.");
                Click(item, 12);
                if (field.IsDropDownOpen || field.SelectedIndex != index)
                    throw new InvalidOperationException($"{name} failed to select item {index}.");
            }
            Console.WriteLine($"{name} opened and selected from both click targets.");
        }
        if (window is CreationWindow creation)
        {
            var gifts = (ComboBox)creation.FindName("Keepsake");
            string[] choices = ["None", "Crimson Amber Medallion", "Lands Between Rune", "Golden Seed",
                "Fanged Imp Ashes", "Cracked Pot", "Stonesword Key", "Bewitching Branch", "Boiled Prawn", "Shabriri's Woe"];
            foreach (var choice in choices)
            {
                gifts.SelectedItem = choice;
                if (creation.SelectedTemplate?.Options.Keepsake != choice)
                    throw new InvalidOperationException($"Could not select {choice}.");
            }
            ((ComboBox)creation.FindName("Body")).SelectedItem = "Type B";
            if (gifts.Items.Count != 1 || creation.SelectedTemplate?.Options.Keepsake != "None")
                throw new InvalidOperationException("An unverified keepsake survived a body type change.");
            Console.WriteLine("All ten Vagabond choices and body-type filtering passed.");
            var classes = (ComboBox)creation.FindName("Origin");
            if (classes.Items.Count != 12) throw new InvalidOperationException("Expected all twelve classes.");
            ((TextBox)creation.FindName("DraftName")).Text = "Test";
            foreach (string label in new[] { "Hero", "Astrologer", "Prophet", "Prisoner", "Confessor", "Idus Knight", "Heavy Knight" })
            {
                classes.SelectedItem = classes.Items.Cast<StartingClass>().Single(c => c.Name == label);
                var draft = creation.SelectedTemplate?.Options;
                if (draft?.Origin.Name != label || draft.Body != "Type A" || draft.Age != "Young"
                    || draft.Appearance != "Warrior" || draft.Keepsake != "None" || gifts.Items.Count != 1
                    || !((Button)creation.FindName("Review")).IsEnabled)
                    throw new InvalidOperationException($"Unexpected options for {label}.");
            }
            Console.WriteLine("All seven new classes can be selected and reviewed.");
        }
        window.Close();
    }

    private static void Click(FrameworkElement field, double x)
    {
        var target = (UIElement)field.InputHitTest(new Point(x, field.ActualHeight / 2));
        foreach (var action in new[] { Mouse.MouseDownEvent, Mouse.MouseUpEvent })
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = action });
        field.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }
}
