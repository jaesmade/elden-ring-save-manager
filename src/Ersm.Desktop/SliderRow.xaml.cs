using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Ersm.Desktop;

public partial class SliderRow : UserControl
{
    private readonly int _preset;
    public int? Value { get; private set; }
    public event Action? Changed;

    public SliderRow(string label, int minimum, int maximum, int preset, int current)
    {
        InitializeComponent();
        _preset = preset;
        Caption.Text = label;
        Range.Text = $"{minimum}–{maximum}   ·   Preset {preset}";
        AutomationProperties.SetName(Scale, label);
        AutomationProperties.SetName(Number, $"{label} value");
        Scale.Maximum = maximum;
        Scale.Minimum = minimum;
        Scale.ValueChanged += (_, _) =>
        {
            if (Value != (int)Scale.Value) Number.Text = ((int)Scale.Value).ToString(CultureInfo.InvariantCulture);
        };
        Number.TextChanged += (_, _) =>
        {
            if (int.TryParse(Number.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                && value >= minimum && value <= maximum)
            {
                Value = value;
                Scale.Value = value;
                Number.ClearValue(BorderBrushProperty);
            }
            else
            {
                Value = null;
                Number.SetResourceReference(BorderBrushProperty, "Warning");
            }
            Changed?.Invoke();
        };
        Number.Text = current.ToString(CultureInfo.InvariantCulture);
    }

    public void Reset() => Number.Text = _preset.ToString(CultureInfo.InvariantCulture);
    private void ResetValue(object sender, RoutedEventArgs e) => Reset();
}
