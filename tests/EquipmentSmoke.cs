#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:project ../src/Ersm.Desktop/Ersm.Desktop.csproj
#:project Ersm.Core.Tests/Ersm.Core.Tests.csproj

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Ersm.Core;
using Ersm.Core.Tests;
using Ersm.Desktop;

internal static class EquipmentSmoke
{
    [STAThread]
    private static void Main()
    {
#pragma warning disable WPF0001
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
#pragma warning restore WPF0001
        const ulong owner = 76561198000000001;
        var root = Directory.CreateTempSubdirectory("ersm-equipment-");
        try
        {
            string start = Path.Combine(root.FullName, "start.sl2");
            var save = new SampleSave(owner);
            save.SetNativeCharacter(1, "Aria");
            save.Write(start);
            var view = SaveView.Load(start);
            var preview = view.Editor.PreviewCharacterEdit(view.Sha256!, 1);
            Check(new TransferWindow(view.Editor, preview));
        }
        finally
        {
            root.Delete(recursive: true);
            app.Shutdown();
        }
    }

    private static void Click(Window window, string name)
    {
        var button = (Button)window.FindName(name);
        if (!button.IsEnabled || !button.IsVisible) throw new InvalidOperationException($"{name} unavailable.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void Check(TransferWindow window)
    {
        window.ShowActivated = window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -10000;
        window.Show();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        var export = (Button)window.FindName("Export");
        void Edit(Action<EquipmentWindow> check)
        {
            var operation = window.Dispatcher.InvokeAsync(() =>
            {
                var dialog = Application.Current.Windows.OfType<EquipmentWindow>().Single();
                try { check(dialog); }
                finally { if (dialog.IsVisible) dialog.Close(); }
            }, DispatcherPriority.ContextIdle);
            Click(window, "EditEquipment");
            if (!operation.Task.IsCompleted) throw new InvalidOperationException("No equipment dialog.");
            operation.Task.GetAwaiter().GetResult();
        }

        Edit(dialog =>
        {
            Click(dialog, "Max");
            dialog.DialogResult = false;
        });
        if (export.IsEnabled) throw new InvalidOperationException("Cancelled gear changes were retained.");
        Edit(dialog =>
        {
            var list = (ListBox)dialog.FindName("Pieces");
            var target = (ComboBox)dialog.FindName("Target");
            var search = (TextBox)dialog.FindName("Search");
            var level = (ComboBox)dialog.FindName("Upgrade");
            if (list.Items.Count != 10 || target.Items.Count != 6 || level.Items.Count != 26)
                throw new InvalidOperationException("Expected the ten equipped Vagabond pieces and standard upgrades.");
            search.Text = "2000000";
            if (list.Items.Count != 1) throw new InvalidOperationException("Item ID search failed.");
            search.Clear();
            level.SelectedIndex = 8;
            if (dialog.Draft.Equipment.Peak != 8) throw new InvalidOperationException("Level selection failed.");
            target.SelectedIndex = 3;
            Click(dialog, "Equip");
            if (((EquipmentPiece)list.SelectedItem).Slot != EquipmentSlot.Right2)
                throw new InvalidOperationException("Swap lost the selected instance.");
            search.Text = "Vagabond Knight Armor";
            if (list.Items.Count != 1 || target.Items.Count != 1 || level.IsVisible)
                throw new InvalidOperationException("Unexpected armor controls.");
            Click(dialog, "Alter");
            Click(dialog, "Review");
            dialog.UpdateLayout();
            if (list.Items.Count != 3 || dialog.Draft.Equipment.Changes != 3 || search.Text != "")
                throw new InvalidOperationException("Review did not include the swap and armor variant.");
            dialog.Width = 745;
            dialog.Height = 490;
            dialog.UpdateLayout();
            if (target.ActualWidth < 90) throw new InvalidOperationException("Narrow equipment controls clipped.");
            Click(dialog, "Apply");
        });
        if (!export.IsEnabled || !((TextBlock)window.FindName("Status")).Text.Contains("0 → 8"))
            throw new InvalidOperationException("The character review is missing the weapon level change.");
        ((TextBox)window.FindName("RuneAmount")).Text = "100";
        Edit(dialog =>
        {
            if (dialog.Draft.Equipment.Changes != 3) throw new InvalidOperationException("Lost gear edits.");
            Click(dialog, "ResetGear");
            Click(dialog, "Apply");
        });
        if (!export.IsEnabled) throw new InvalidOperationException("Reset discarded held runes.");
        Click(window, "ResetRunes");
        if (export.IsEnabled) throw new InvalidOperationException("A reset left changes behind.");
        window.Close();
        Console.WriteLine("Equipment search, upgrades, swapping, alteration, review, narrow layout, cancel and reset passed.");
    }
}
