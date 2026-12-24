using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class LooksWindow : Window
{
    private readonly List<(AppearanceSlider Slider, SliderRow Row)> _rows = [];
    public AppearanceEdits Result { get; private set; }

    public LooksWindow(CharacterDraft draft, IReadOnlyList<AppearanceSlider> sliders)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Preset.Text = $"{draft.Origin.Name} · {draft.Body} · {draft.Appearance} · {draft.Age}";
        Result = draft.Looks;
        foreach (var slider in sliders)
        {
            var row = new SliderRow(slider.Label, slider.Minimum, slider.Maximum, slider.Default,
                draft.Looks.ValueFor(slider));
            row.Changed += ValidateFields;
            Fields.Children.Add(row);
            _rows.Add((slider, row));
        }
        ValidateFields();
    }

    private void ValidateFields()
    {
        Apply.IsEnabled = _rows.All(field => field.Row.Value.HasValue);
        Feedback.SetResourceReference(ForegroundProperty, Apply.IsEnabled ? "Muted" : "Warning");
        Feedback.Text = Apply.IsEnabled ? "Custom looks are available for export only. Reset to use the preset."
            : "Enter a whole number within the displayed range.";
    }

    private void ResetAll(object sender, RoutedEventArgs e)
    {
        foreach (var field in _rows) field.Row.Reset();
    }

    private void ApplyChanges(object sender, RoutedEventArgs e)
    {
        if (!Apply.IsEnabled) return;
        var edits = AppearanceEdits.Empty;
        foreach (var (slider, row) in _rows) edits = edits.WithValue(slider, row.Value!.Value);
        Result = edits;
        DialogResult = true;
    }
}
