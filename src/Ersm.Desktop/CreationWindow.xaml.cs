using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class CreationWindow : Window
{
    private readonly int _slot;
    private CharacterDraft? _draft;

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
        _draft = Origin.SelectedItem is StartingClass origin && Body.SelectedItem is string body
            && Age.SelectedItem is string age && Appearance.SelectedItem is string preset
            && Keepsake.SelectedItem is string keepsake
            ? new CharacterDraft(_slot, DraftName.Text, origin, body, preset, keepsake) { Age = age }
            : null;
        CopyDraft.IsEnabled = error == null && _draft != null;
        PreviewAppearance(_draft);
    }

    private void PreviewAppearance(CharacterDraft? draft)
    {
        var appearance = draft == null ? null : V260Appearance.FromDraft(draft);
        AppearanceSummary.Text = draft == null ? "" : $"{draft.Body} · {draft.Appearance} · {draft.Age}";
        Palette.Visibility = appearance == null ? Visibility.Collapsed : Visibility.Visible;
        if (appearance == null)
        {
            if (draft != null) AppearanceSummary.Text += " · Text only";
            return;
        }

        SetColor(SkinColor, appearance.Skin);
        SetColor(HairColor, appearance.Hair);
        SetColor(EyeColor, appearance.Eyes);

        static void SetColor(Border swatch, (byte R, byte G, byte B) rgb)
        {
            swatch.Background = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
            swatch.ToolTip = $"RGB {rgb.R}, {rgb.G}, {rgb.B}";
        }
    }

    private void CopySummary(object sender, RoutedEventArgs e)
    {
        if (_draft == null || !CopyDraft.IsEnabled) return;
        try
        {
            Clipboard.SetText(_draft.Summary);
            Feedback.Text = "Build copied to clipboard.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Feedback.Text = "Clipboard unavailable. Try copying again.";
        }
    }
}
