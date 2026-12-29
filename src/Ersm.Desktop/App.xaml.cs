using System.IO;
using System.Windows;

namespace Ersm.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (local.Length > 0) DisplayResources.LoadPreferences(Path.Combine(local, "ERSM"));
        base.OnStartup(e);
    }
}
