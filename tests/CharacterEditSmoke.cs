#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:project ../src/Ersm.Desktop/Ersm.Desktop.csproj

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Ersm.Core;
using Ersm.Desktop;

internal static class CharacterEditSmoke
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Supply a disposable v260 save with occupied slots.");
#pragma warning disable WPF0001
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
#pragma warning restore WPF0001
        var view = SaveView.Load(Path.GetFullPath(args[0]));
        if (!view.CanSwap) throw new InvalidDataException(view.Error ?? "Expected an occupied v260 roster.");
        var editor = view.Editor;
        int checkedSlots = 0;
        foreach (var slot in view.Slots.Where(s => !s.Empty))
        {
            var preview = editor.PreviewCharacterEdit(view.Sha256!, slot.Slot.Number);
            if (preview.OriginalRunes is not { } runes)
                throw new InvalidDataException($"Rune data unavailable in slot {slot.Number}.");
            if (checkedSlots++ == 0) CheckWindow(new TransferWindow(editor, preview), slot.Name, runes);
            var renamed = preview.WithName($"Test雪{slot.Number}");
            var draft = runes.Held == RuneBalance.MaxHeld || runes.Lifetime == uint.MaxValue
                ? renamed.WithHeldRunes(0) : renamed.WithAddedRunes(1);
            string output = Path.Combine(Path.GetTempPath(), $"ersm-edit-{Guid.NewGuid():N}.sl2");
            editor.ExportCharacterEdit(draft, output, true);
            try
            {
                var result = SaveView.Load(output);
                var reopened = result.Editor.PreviewCharacterEdit(result.Sha256!, slot.Slot.Number);
                if (reopened.Original != draft.Proposed || reopened.OriginalRunes != draft.ProposedRunes)
                    throw new InvalidDataException("Reopened character differs from the review.");
            }
            finally { File.Delete(output); }
        }
        if (SaveView.Load(view.Path).Sha256 != view.Sha256) throw new IOException("Source changed.");
        Console.WriteLine($"Edit dialog passed. {checkedSlots} temporary exports reopened. Source unchanged.");
        app.Shutdown();
    }

    private static void CheckWindow(TransferWindow window, string original, RuneBalance saved)
    {
        window.ShowActivated = window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -10000;
        window.Show();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        var name = (TextBox)window.FindName("EditedName");
        var export = (Button)window.FindName("Export");
        var reset = (Button)window.FindName("ResetName");
        if (!name.IsVisible || name.Text != original || export.IsEnabled || ((Button)window.FindName("Apply")).IsVisible)
            throw new InvalidOperationException("Unexpected edit actions on a local save.");
        name.Text = "12345678901234🐺";
        if (!export.IsEnabled || ((TextBlock)window.FindName("IncomingName")).Text != name.Text
            || ((TextBlock)window.FindName("CurrentName")).Text != original)
            throw new InvalidOperationException("Name comparison failed.");
        name.Text += "x";
        if (export.IsEnabled) throw new InvalidOperationException("The name is too long.");
        reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (name.Text != original || export.IsEnabled || reset.IsEnabled)
            throw new InvalidOperationException("Reset failed.");
        var mode = (ComboBox)window.FindName("RuneMode");
        var amount = (TextBox)window.FindName("RuneAmount");
        var resetRunes = (Button)window.FindName("ResetRunes");
        if (!mode.IsVisible || !amount.IsEnabled || amount.Text != saved.Held.ToString())
            throw new InvalidOperationException("The current amount is missing.");
        mode.SelectedIndex = 1;
        if (amount.Text != "0" || export.IsEnabled)
            throw new InvalidOperationException("Switching to Add changed the draft.");
        name.Text = "Rune test";
        foreach (string text in new[] { "", "-1", "2.5", "1000000000", "4294967296" })
        {
            amount.Text = text;
            if (export.IsEnabled) throw new InvalidOperationException("An invalid balance allowed saving.");
        }
        resetRunes.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!export.IsEnabled || name.Text != "Rune test") throw new InvalidOperationException("Lost the rename.");
        if (saved.Held < RuneBalance.MaxHeld && saved.Lifetime < uint.MaxValue)
        {
            amount.Text = "1";
            reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!export.IsEnabled || !((TextBlock)window.FindName("IncomingDetail")).Text.Contains($"{saved.Held + 1:N0}"))
                throw new InvalidOperationException("The rune-only review failed.");
        }
        else reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        mode.SelectedIndex = 0;
        if (export.IsEnabled || amount.Text != saved.Held.ToString())
            throw new InvalidOperationException("Set balance did not restore the saved value.");
        window.Close();
    }
}
