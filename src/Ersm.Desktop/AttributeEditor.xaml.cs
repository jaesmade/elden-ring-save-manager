using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class AttributeEditor : UserControl
{
    private sealed class Row(string label, int minimum, int saved, Action update) : INotifyPropertyChanged
    {
        public string Label => label;
        public int Minimum => minimum;
        public int Saved => saved;
        public string Text
        {
            get;
            set
            {
                if (value == field) return;
                field = value;
                PropertyChanged?.Invoke(this, new(null));
                update();
            }
        } = saved.ToString(CultureInfo.InvariantCulture);
        public int Value => int.TryParse(Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : -1;
        public bool Valid => Value >= minimum && Value <= CharacterAttributes.Maximum;
        public bool Changed => Value != saved;
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private CharacterStats _stats = null!;
    private Row[] _rows = [];
    private bool _updating;
    public event Action? Changed;
    public CharacterAttributes? Attributes { get; private set; }
    public string? Error { get; private set; }

    public AttributeEditor()
    {
        InitializeComponent();
        TargetLevel.TextChanged += (_, _) => RefreshAllocation();
    }

    public void Initialize(CharacterStats stats)
    {
        _stats = stats;
        Origin.Text = stats.Origin.Name;
        var minimum = CharacterAttributes.Minimums(stats.Origin).Values();
        var saved = stats.Attributes.Values();
        _rows = CharacterAttributes.Names.Select((label, i) =>
            new Row(label, minimum[i], saved[i], RefreshAllocation)).ToArray();
        Rows.ItemsSource = _rows;
        RefreshAllocation();
    }

    private int Target => int.TryParse(TargetLevel.Text, NumberStyles.None,
        CultureInfo.InvariantCulture, out int level) ? level : -1;

    private void RefreshAllocation()
    {
        if (_updating || _rows.Length == 0) return;
        var origin = _stats.Origin;
        Attributes = CharacterAttributes.FromValues(_rows.Select(r => r.Value).ToArray());
        Error = Attributes.Error(origin);
        bool hasTarget = TargetLevel.Text.Length > 0;
        ResetStats.IsEnabled = hasTarget || _rows.Any(r => r.Changed);
        Spread.IsEnabled = false;
        if (Error == null && hasTarget)
        {
            if (Target < origin.Level || Target > CharacterAttributes.MaximumLevel)
                Error = $"Choose a target from {origin.Level} to {CharacterAttributes.MaximumLevel}, or leave it blank.";
            else if (Target != Attributes.Level)
            {
                int delta = Target - Attributes.Level;
                Spread.IsEnabled = true;
                Error = $"{(delta > 0 ? "Add" : "Remove")} {Math.Abs(delta)} point{(Math.Abs(delta) == 1 ? "" : "s")} to reach level {Target}.";
            }
        }
        Allocation.Text = Error ?? (hasTarget ? $"Level {Target} · All points assigned."
            : $"Level {Attributes.Level} · Leave the target blank to adjust freely.");
        Allocation.SetResourceReference(ForegroundProperty, Error == null ? "Muted" : "Gold");
        Changed?.Invoke();
    }

    private void ResetOne(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Row row }) row.Text = row.Saved.ToString(CultureInfo.InvariantCulture);
    }

    private void ResetAll(object sender, RoutedEventArgs e) => SetRows(_stats.Attributes, clearTarget: true);

    private void Distribute(object sender, RoutedEventArgs e)
    {
        if (Spread.IsEnabled && Attributes != null)
            SetRows(Attributes.SpreadToLevel(_stats.Origin, Target), clearTarget: false);
    }

    private void SetRows(CharacterAttributes values, bool clearTarget)
    {
        _updating = true;
        try
        {
            if (clearTarget) TargetLevel.Clear();
            int[] stats = values.Values();
            for (int i = 0; i < stats.Length; i++) _rows[i].Text = stats[i].ToString(CultureInfo.InvariantCulture);
        }
        finally { _updating = false; }
        RefreshAllocation();
    }
}
