#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:project ../src/Ersm.Desktop/Ersm.Desktop.csproj
#:project Ersm.Core.Tests/Ersm.Core.Tests.csproj

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Ersm.Core.Tests;
using Ersm.Desktop;

internal static class WorkspaceSmoke
{
    [STAThread]
    private static void Main()
    {
#pragma warning disable WPF0001
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
#pragma warning restore WPF0001
        var root = Directory.CreateTempSubdirectory("ersm-workspace-");
        try
        {
            string path = Path.Combine(root.FullName, "ER0000.sl2");
            var save = new SampleSave(76561198000000001);
            DisplayResources.LoadPreferences(root.FullName);
            save.SetNativeCharacter(1, "Aria");
            save.SetNativeCharacter(2, "Rowan");
            save.Write(path);
            var view = SaveView.Load(path);
            var preview = view.Editor.PreviewCharacterEdit(view.Sha256!, 1);
            var window = new TransferWindow(view.Editor, preview)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000,
                ShowActivated = false, ShowInTaskbar = false
            };
            window.Show();
            void Wait() => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Wait();
            var create = new CreationWindow(3, view.Editor.SteamId);
            var reveal = (CheckBox)create.FindName("RevealMap");
            var summary = (TextBlock)create.FindName("StartSummary");
            if (reveal.IsChecked != false) throw new InvalidOperationException("Map reveal default");
            reveal.IsChecked = true;
            reveal.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            if (!summary.Text.Contains("Export only")) throw new InvalidOperationException("Map reveal summary");
            create.Close();
            var menu = (AppBar)window.FindName("EditorMenu");
            var host = (ContentControl)window.FindName("ToolPage");
            var review = (Button)window.FindName("ReviewDraft");
            var export = (Button)window.FindName("Export");
            void Click(string id, FrameworkElement? container = null)
            {
                var button = (Button)(container ?? window).FindName(id);
                if (!button.IsVisible || !button.IsEnabled) throw new InvalidOperationException(id);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait();
            }
            void Toggle(string id)
            {
                var item = (MenuItem)menu.FindName(id);
                item.IsChecked = !item.IsChecked;
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait();
            }
            Click("EditMaps");
            var maps = (MapPage)host.Content;
            ((TextBox)maps.FindName("Search")).Text = "West Limgrave";
            ((ComboBox)maps.FindName("Filter")).SelectedIndex = 1;
            Click("Bulk", maps);
            if (!review.Content.ToString()!.Contains("(1)")) throw new InvalidOperationException("Fog count");
            ((ComboBox)maps.FindName("Filter")).SelectedIndex = 0;
            Click("Add", maps);
            if (!review.Content.ToString()!.Contains("(1)")) throw new InvalidOperationException("Map count");
            Click("Reset", maps);
            Click("EditGraces");
            var grace = (GracePage)host.Content;
            ((TextBox)grace.FindName("Search")).Text = "Gatefront";
            Click("Add", grace);
            if (!review.Content.ToString()!.Contains("(1)")) throw new InvalidOperationException("Count");
            Click("EditSpirits");
            var spirit = (SpiritPage)host.Content;
            ((ComboBox)spirit.FindName("Filter")).SelectedIndex = 1;
            Click("Missing", spirit);
            ((ListBox)spirit.FindName("Catalog")).SelectedIndex = 3;
            if (!review.Content.ToString()!.Contains("(7)")) throw new InvalidOperationException("Mixed count");
            var dark = window.Background;
            var padding = (Thickness)spirit.FindResource("TablePadding");
            Toggle("Compact");
            Toggle("LightMode");
            Toggle("Seconds");
            string settings = Path.Combine(root.FullName, "settings.json");
            var saved = File.ReadAllBytes(settings);
            var light = window.Background;
            if (Equals(dark, light) || ((Thickness)spirit.FindResource("TablePadding")).Top >= padding.Top ||
                ((TextBlock)window.FindName("PlaySeconds")).IsVisible || !ReferenceEquals(spirit, host.Content))
                throw new InvalidOperationException("Appearance switch");
            Click("EditGraces");
            grace = (GracePage)host.Content;
            if (((TextBox)grace.FindName("Search")).Text != "Gatefront")
                throw new InvalidOperationException("Lost search");
            Click("ReviewDraft");
            if (((ItemsControl)window.FindName("ReviewRows")).Items.Count != 7 ||
                !export.IsVisible || !export.IsEnabled || ((Button)window.FindName("Apply")).IsEnabled)
                throw new InvalidOperationException("Mixed draft review");
            window.Width = 830;
            window.Height = 530;
            Wait();
            Click("Tools");
            Click("EditGraces");
            grace = (GracePage)host.Content;
            Click("Reset", grace);
            Click("Tools");
            Click("EditSpirits");
            spirit = (SpiritPage)host.Content;
            if (((ComboBox)spirit.FindName("Filter")).SelectedIndex != 1 ||
                ((ListBox)spirit.FindName("Catalog")).SelectedIndex != 3)
                throw new InvalidOperationException("Lost filter or selection");
            Click("Reset", spirit);
            Click("ReviewDraft");
            if (export.IsEnabled || !review.Content.ToString()!.Contains("(0)"))
                throw new InvalidOperationException("Reset failed");
            Toggle("LightMode");
            Toggle("Compact");
            Toggle("Seconds");
            window.Close();
            File.WriteAllBytes(settings, saved);
            DisplayResources.LoadPreferences(root.FullName);
            var restored = new AppBar();
            if (!((MenuItem)restored.FindName("Compact")).IsChecked ||
                !((MenuItem)restored.FindName("LightMode")).IsChecked ||
                ((MenuItem)restored.FindName("Seconds")).IsChecked)
                throw new InvalidOperationException("Display preferences did not survive reload.");
            File.WriteAllText(settings, "{");
            DisplayResources.LoadPreferences(root.FullName);
            var defaults = new AppBar();
            if (((MenuItem)defaults.FindName("Compact")).IsChecked ||
                ((MenuItem)defaults.FindName("LightMode")).IsChecked ||
                !((MenuItem)defaults.FindName("Seconds")).IsChecked)
                throw new InvalidOperationException("Damaged settings did not restore defaults.");
            if (SaveView.Load(path).Sha256 != view.Sha256) throw new InvalidOperationException("Source changed.");
            Console.WriteLine("Workspace menu, density, theme, seconds, filters, mixed review and narrow navigation passed.");
        }
        finally
        {
            root.Delete(recursive: true);
            app.Shutdown();
        }
    }
}
