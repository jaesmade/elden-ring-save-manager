using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class CreationWindow : Window
{
    private readonly int _slot;

    public CreationWindow(int slot)
    {
        InitializeComponent();
        _slot = slot;
        Heading.Text = $"Create character   ·   Slot {slot:D2}";
        Origin.ItemsSource = StartingClass.BaseClasses;
        Body.ItemsSource = new[] { "Type A", "Type B" };
        Age.ItemsSource = new[] { "Young", "Mature", "Aged" };
        Appearance.ItemsSource = new[] { "Warrior", "Truth-Seeker", "Aristocrat", "Loner", "Northerner",
            "Seafarer", "Reedlander", "Draconian", "Nightfolk", "Numen" };
        Keepsake.ItemsSource = new[] { "None", "Crimson Amber Medallion", "Lands Between Rune",
            "Golden Seed", "Fanged Imp Ashes", "Cracked Pot", "Stonesword Key", "Bewitching Branch",
            "Boiled Prawn", "Shabriri's Woe" };
        foreach (var choice in new[] { Origin, Body, Age, Appearance, Keepsake })
        {
            choice.SelectedIndex = 0;
            choice.SelectionChanged += (_, _) => ValidateDraft();
        }
        DraftName.TextChanged += (_, _) => ValidateDraft();
        Loaded += (_, _) => DraftName.Focus();
        ValidateDraft();
    }

    private void ValidateDraft()
    {
        string? error = CharacterDraft.NameError(DraftName.Text);
        Feedback.Text = error ?? $"{DraftName.Text.Length} / 16 UTF-16 units";
        CopyDraft.IsEnabled = error == null && Origin.SelectedItem != null && Body.SelectedItem != null
            && Age.SelectedItem != null && Appearance.SelectedItem != null && Keepsake.SelectedItem != null;
    }

    private void CopySummary(object sender, RoutedEventArgs e)
    {
        var draft = new CharacterDraft(_slot, DraftName.Text, (StartingClass)Origin.SelectedItem,
            (string)Body.SelectedItem, (string)Appearance.SelectedItem, (string)Keepsake.SelectedItem)
            { Age = (string)Age.SelectedItem };
        try
        {
            Clipboard.SetText(draft.Summary);
            Feedback.Text = "Build copied to clipboard.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Feedback.Text = "Clipboard unavailable. Try copying again.";
        }
    }
}
