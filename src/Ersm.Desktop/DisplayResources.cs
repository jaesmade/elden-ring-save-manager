using System.Windows;

namespace Ersm.Desktop;

// Each window and popup imports Theme.xaml. Share the active palette so
// changing a display option also updates controls that are already open.
public sealed class DisplayResources : ResourceDictionary
{
    private static readonly ResourceDictionary Shared = new();
    internal static bool IsLight { get; private set; }
    internal static bool Compact { get; private set; }
    internal static bool Seconds { get; private set; } = true;

    static DisplayResources()
    {
        SetPalette(false);
        SetDensity(false);
        ShowSeconds(true);
    }

    public DisplayResources() => MergedDictionaries.Add(Shared);

    internal static void SetPalette(bool light)
    {
        string name = light ? "Daylight" : "Gilded";
        var colors = new ResourceDictionary { Source = new Uri($"/ERSM;component/{name}.xaml", UriKind.Relative) };
        var palettes = Shared.MergedDictionaries;
        if (palettes.Count == 0) palettes.Add(colors);
        else palettes[0] = colors;
        IsLight = light;
#pragma warning disable WPF0001
        if (Application.Current is { } app)
            app.ThemeMode = light ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
    }

    internal static void SetDensity(bool compact)
    {
        Compact = compact;
        Shared["SlotHeight"] = compact ? 36d : 47d;
        Shared["TablePadding"] = compact ? new Thickness(10, 3, 10, 3) : new Thickness(12, 8, 12, 8);
    }

    internal static void ShowSeconds(bool enabled)
    {
        Seconds = enabled;
        Shared["SecondsVisibility"] = enabled ? Visibility.Visible : Visibility.Collapsed;
    }
}
