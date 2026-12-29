using System.Windows;
using System.Windows.Controls;

namespace Ersm.Desktop;

public partial class AppBar : UserControl
{
    public AppBar()
    {
        InitializeComponent();
        Compact.Click += ChangeSetting;
        LightMode.Click += ChangeSetting;
        Seconds.Click += ChangeSetting;
        Sync();
        Exit.Click += (_, _) => Window.GetWindow(this)?.Close();
    }

    private void ChangeSetting(object sender, RoutedEventArgs e)
    {
        if (sender == Compact) DisplayResources.SetDensity(Compact.IsChecked);
        else if (sender == LightMode) DisplayResources.SetPalette(LightMode.IsChecked);
        else if (sender == Seconds) DisplayResources.ShowSeconds(Seconds.IsChecked);
        if (!DisplayResources.SavePreferences())
            Show("Settings", "This change applies now, but ERSM could not save it for next time.");
    }

    internal void Sync()
    {
        Compact.IsChecked = DisplayResources.Compact;
        LightMode.IsChecked = DisplayResources.IsLight;
        Seconds.IsChecked = DisplayResources.Seconds;
    }

    internal void ForCharacter(Action review)
    {
        OpenSave.Visibility = Reload.Visibility = Visibility.Collapsed;
        Roster.Visibility = Visibility.Visible;
        Roster.Header = "_Review changes";
        Roster.InputGestureText = "Ctrl+R";
        Roster.Click += (_, _) => review();
        Exit.Header = "_Close editor";
    }

    private void Shortcuts(object sender, RoutedEventArgs e) => Show("Keyboard shortcuts",
        "On the roster\nCtrl+O    Open a save\nF5             Refresh saves\nCtrl+M    Migrate a character\n\nIn the character editor\nCtrl+F    Search the current list\nCtrl+R    Review changes\n\nAlt+F, Alt+S or Alt+H opens a menu.");

    private void Safety(object sender, RoutedEventArgs e) => Show("Editing safely",
        "Keep a backup outside the game folder. Close Elden Ring and wait for Steam Cloud before editing.\n\nReview the slot and destination. Export creates a separate file. Saving to Steam replaces the selected save. Test experimental changes on an offline copy.");

    private void About(object sender, RoutedEventArgs e) => Show("About ERSM",
        "Elden Ring Save Editor\nOffline editor for Windows Steam saves.\n\nDisplay settings are saved for your Windows account.");

    private void Show(string title, string text) =>
        MessageBox.Show(Window.GetWindow(this), text, title, MessageBoxButton.OK, MessageBoxImage.Information);
}
