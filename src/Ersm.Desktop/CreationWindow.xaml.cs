using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ersm.Core;
using Microsoft.Win32;

namespace Ersm.Desktop;

public partial class CreationWindow : Window
{
    private readonly int _slot;
    private readonly ulong _owner;
    private static string? _folder;
    private IReadOnlyList<CreationTemplate> _templates = [];
    private bool _updating;
    private CharacterDraft? _draft;
    public CreationTemplate? SelectedTemplate { get; private set; }
    public string CharacterName => DraftName.Text;
    public AppearanceEdits Looks { get; private set; } = AppearanceEdits.Empty;

    public CreationWindow(int slot, ulong owner)
    {
        InitializeComponent();
        RevealMap.Click += (_, _) => ValidateDraft();
        _slot = slot;
        _owner = owner;
        Heading.Text = $"Create character   ·   Slot {slot:D2}";
        foreach (var choice in new[] { Origin, Body, Age, Appearance, Keepsake })
            choice.SelectionChanged += ChangeOption;
        DraftName.TextChanged += (_, _) => ValidateDraft();
        Loaded += (_, _) => DraftName.Focus();
        ShowNativeStarts();
    }

    private void UseNativeStarts(object sender, RoutedEventArgs e) => ShowNativeStarts();

    private void ShowNativeStarts()
    {
        _templates = CreationTemplate.NativeStarts(_owner);
        SourceInfo.Text = "Native generation · v260 with DLC";
        SourceInfo.ToolTip = null;
        ChooseFolder.Content = "Use sample folder…";
        UseNative.Visibility = Visibility.Collapsed;
        Fields.IsEnabled = true;
        FilterChoices();
    }

    private async void ChooseStarts(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Choose your folder of fresh .sl2 saves" };
        if (_folder != null) dialog.InitialDirectory = _folder;
        if (dialog.ShowDialog(this) == true && DiscardLooks()) await LoadStartsAsync(dialog.FolderName);
    }

    private void CustomizeLooks(object sender, RoutedEventArgs e)
    {
        if (_draft == null || SelectedTemplate is not { Sliders.Count: > 0 } template) return;
        var window = new LooksWindow(_draft, template.Sliders) { Owner = this };
        if (window.ShowDialog() != true) return;
        Looks = window.Result;
        ValidateDraft();
    }

    private bool DiscardLooks()
    {
        if (Looks.IsEmpty) return true;
        if (MessageBox.Show(this, "Changing starting options will reset your custom looks. Continue?",
            "Reset custom looks?", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            != MessageBoxResult.Yes) return false;
        Looks = AppearanceEdits.Empty;
        return true;
    }

    private void ChangeOption(object sender, SelectionChangedEventArgs e)
    {
        if (_updating) return;
        if (DiscardLooks()) FilterChoices();
        else
        {
            _updating = true;
            try { ((ComboBox)sender).SelectedItem = e.RemovedItems[0]; }
            finally { _updating = false; }
        }
    }

    private async Task LoadStartsAsync(string folder)
    {
        ChooseFolder.IsEnabled = UseNative.IsEnabled = Fields.IsEnabled = Review.IsEnabled = CopyDraft.IsEnabled = false;
        Customize.Visibility = Visibility.Collapsed;
        UseNative.Visibility = Visibility.Visible;
        ChooseFolder.Content = "Choose folder…";
        SourceInfo.Text = "Checking fresh saves for this Steam account…";
        SourceInfo.ToolTip = folder;
        _templates = [];
        try
        {
            _templates = await Task.Run(() => CreationTemplate.Discover(folder, _owner));
            if (_templates.Count > 0) _folder = folder;
            SourceInfo.Text = _templates.Count == 0
                ? "No verified starts found. Choose a folder with fresh v260 saves from this Steam account."
                : $"{_templates.Count} verified starts. Only tested combinations from this Steam account are available.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SourceInfo.Text = "Choose a readable folder with your fresh v260 .sl2 saves.";
        }
        ChooseFolder.IsEnabled = UseNative.IsEnabled = true;
        Fields.IsEnabled = _templates.Count > 0;
        FilterChoices();
        DraftName.Focus();
    }

    private void FilterChoices()
    {
        if (_updating) return;
        _updating = true;
        try
        {
            IEnumerable<CreationTemplate> matches = _templates;
            Select(Origin, StartingClass.All.Where(c => matches.Any(t => t.Options.Origin == c)));
            matches = matches.Where(t => t.Options.Origin == Origin.SelectedItem as StartingClass);
            Select(Body, new[] { "Type A", "Type B" }.Where(b => matches.Any(t => t.Options.Body == b)));
            matches = matches.Where(t => t.Options.Body == Body.SelectedItem as string);
            Select(Age, new[] { "Young", "Mature", "Aged" }.Where(a => matches.Any(t => t.Options.Age == a)));
            matches = matches.Where(t => t.Options.Age == Age.SelectedItem as string);
            Select(Appearance, matches.Select(t => t.Options.Appearance).Distinct());
            matches = matches.Where(t => t.Options.Appearance == Appearance.SelectedItem as string);
            Select(Keepsake, matches.Select(t => t.Options.Keepsake).Distinct());
            SelectedTemplate = matches.SingleOrDefault(t => t.Options.Keepsake == Keepsake.SelectedItem as string);
        }
        finally { _updating = false; }
        ValidateDraft();

        static void Select<T>(ComboBox combo, IEnumerable<T> values)
        {
            var items = values.ToArray();
            if (combo.Items.Cast<T>().SequenceEqual(items)) return;
            var previous = combo.SelectedItem;
            combo.ItemsSource = items;
            combo.SelectedIndex = previous is T selected && Array.IndexOf(items, selected) >= 0
                ? Array.IndexOf(items, selected) : items.Length > 0 ? 0 : -1;
        }
    }

    private void ValidateDraft()
    {
        string? error = CharacterDraft.NameError(DraftName.Text);
        var source = SelectedTemplate;
        _draft = source == null ? null : source.Options with { Slot = _slot, Name = CharacterName, Looks = Looks };
        Customize.Visibility = source is { Sliders.Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        Feedback.Text = source == null ? "" : error ?? $"{DraftName.Text.Length} / 16 UTF-16 units";
        StartSummary.Text = source == null ? "" :
            !Looks.IsEmpty ? "Custom looks · Export only. Reset all sliders to use the preset." :
            source.IsNative ? "New start · 0s playtime. Review the roster before saving." :
            $"Inherits the starting world and {source.Playtime.TotalSeconds:0}s playtime from {Path.GetFileName(source.FilePath)}, slot {source.SourceSlot:D2}.";
        if (source != null && RevealMap.IsChecked == true)
            StartSummary.Text = "All map fragments revealed and fog cleared · Export only. Sites of Grace stay unchanged.";
        StartSummary.ToolTip = source?.FilePath;
        Review.IsEnabled = CopyDraft.IsEnabled = error == null && _draft != null;
        PreviewAppearance(_draft);
    }

    private void ReviewCreation(object sender, RoutedEventArgs e)
    {
        if (Review.IsEnabled && SelectedTemplate != null) DialogResult = true;
    }

    private void PreviewAppearance(CharacterDraft? draft)
    {
        var appearance = draft == null ? null : V260Appearance.FromDraft(draft);
        AppearanceSummary.Text = draft == null ? "" : $"{draft.Body} · {draft.Appearance} · {draft.Age}{draft.LooksSummary}";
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
            Clipboard.SetText(_draft.Summary + (RevealMap.IsChecked == true ? Environment.NewLine + "All fragments revealed and fog cleared" : ""));
            Feedback.Text = "Build copied to clipboard.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Feedback.Text = "Clipboard unavailable. Try copying again.";
        }
    }
}
