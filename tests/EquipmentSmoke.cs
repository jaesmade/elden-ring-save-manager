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
        Edit(dialog =>
        {
            void Add(string query, int category, string expected, int? missing = null)
            {
                var select = dialog.Dispatcher.InvokeAsync(() =>
                {
                    var picker = Application.Current.Windows.OfType<AddGearWindow>().Single();
                    try
                    {
                        ((ComboBox)picker.FindName("Category")).SelectedIndex = category;
                        var search = (TextBox)picker.FindName("Search");
                        search.Text = "no such equipment";
                        var bulk = (Button)picker.FindName("AddMissing");
                        if (((Button)picker.FindName("Add")).IsEnabled || bulk.IsVisible)
                            throw new InvalidOperationException("An empty search can add equipment.");
                        search.Text = query;
                        if (picker.Choice?.Name != expected) throw new InvalidOperationException("Unexpected gear result.");
                        if (((FrameworkElement)picker.FindName("LegendaryNotice")).IsVisible != picker.Choice.IsLegendary)
                            throw new InvalidOperationException("Wrong legendary collection notice.");
                        if (missing is int count)
                        {
                            if (((ListBox)picker.FindName("Choices")).Items.Count != 9 || !bulk.IsVisible ||
                                bulk.IsEnabled != (count > 0) || (count > 0 && !Equals(bulk.Content, $"Add missing ({count})")))
                                throw new InvalidOperationException("Incorrect missing legendary armament count.");
                            if (count > 0) Click(picker, "AddMissing");
                            else picker.DialogResult = false;
                            return;
                        }
                        if (bulk.IsVisible) throw new InvalidOperationException("Bulk add offered for a filtered list.");
                        Click(picker, "Add");
                    }
                    finally { if (picker.IsVisible) picker.Close(); }
                }, DispatcherPriority.ContextIdle);
                Click(dialog, "AddGear");
                if (!select.Task.IsCompleted) throw new InvalidOperationException("No gear picker.");
                select.Task.GetAwaiter().GetResult();
            }

            Add("Bolt of Gransax", 0, "Bolt of Gransax");
            Add("", 6, "Bolt of Gransax", 8);
            Add("", 6, "Bolt of Gransax", 0);
            if (dialog.Draft.Equipment.LegendaryCount != 9 || dialog.Draft.Equipment.Changes != 9)
                throw new InvalidOperationException("Bulk add missed or duplicated weapons.");
            Click(dialog, "UndoGear");
            if (dialog.Draft.Equipment.LegendaryCount != 1 || dialog.Draft.Equipment.Changes != 1)
                throw new InvalidOperationException("Undo did not restore the single legendary addition.");
            Click(dialog, "UndoGear");
            if (dialog.Draft.Equipment.Changes != 0) throw new InvalidOperationException("Undo left legendary gear.");
            Add("Uchigatana", 1, "Uchigatana");
            var list = (ListBox)dialog.FindName("Pieces");
            var target = (ComboBox)dialog.FindName("Target");
            var skill = (ComboBox)dialog.FindName("Skill");
            var affinity = (ComboBox)dialog.FindName("Affinity");
            if (list.SelectedItem is not EquipmentPiece { Added: true, Id: 9000000 })
                throw new InvalidOperationException("New weapon was not selected.");
            target.SelectedIndex = 1;
            Click(dialog, "Equip");
            ((ComboBox)dialog.FindName("Upgrade")).SelectedIndex = 12;
            skill.SelectedItem = skill.Items.Cast<WeaponSkill>().Single(s => s.Name == "Bloody Slash");
            if (!Equals(affinity.SelectedItem, "Blood") || affinity.Items.Contains("Cold"))
                throw new InvalidOperationException("Wrong affinity defaults or restrictions.");
            affinity.SelectedItem = "Occult";
            if (list.SelectedItem is not EquipmentPiece { Id: 9001212, AshId: 20400, Slot: EquipmentSlot.Right1 })
                throw new InvalidOperationException("Affinity did not preserve the new weapon, slot and level.");
            skill.SelectedIndex = 0;
            if (list.SelectedItem is not EquipmentPiece { Id: 9000012, AshId: 0 } || affinity.IsEnabled)
                throw new InvalidOperationException("Removing the Ash did not restore Standard.");
            Click(dialog, "UndoGear");
            if (list.SelectedItem is not EquipmentPiece { Id: 9001212, AshId: 20400 })
                throw new InvalidOperationException("Undo lost the previous skill.");
            Add("Drake Knight Helm", 2, "Drake Knight Helm");
            Click(dialog, "Equip");
            Click(dialog, "Review");
            if (dialog.Draft.Equipment.Changes != 4 || dialog.Draft.Equipment.Pieces.Count(p => p.Added) != 2)
                throw new InvalidOperationException("The review lost new or displaced items.");
            Add("", 6, "Bolt of Gransax", 9);
            Click(dialog, "Review");
            if (list.Items.Count != 13 || !((TextBlock)dialog.FindName("Feedback")).Text.Contains("0 → 9/9"))
                throw new InvalidOperationException("The equipment review is missing the collection change.");
            Click(dialog, "Apply");
        });
        if (!export.IsEnabled || !((TextBlock)window.FindName("Status")).Text.Contains("Legendary armaments 0 → 9/9"))
            throw new InvalidOperationException("New gear or collection progress failed to reach the character draft.");
        Edit(dialog =>
        {
            Click(dialog, "ResetGear");
            Click(dialog, "Apply");
        });
        if (export.IsEnabled) throw new InvalidOperationException("Pending additions survived a reset.");
        window.Close();
        Console.WriteLine("Equipment additions, legendary armaments, Ashes, affinities, upgrades, swapping, alteration, review, undo and reset passed.");
    }
}
