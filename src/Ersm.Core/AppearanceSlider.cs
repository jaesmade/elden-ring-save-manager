using System.Collections.Immutable;

namespace Ersm.Core;

// A control belongs to one tested start. Only the built-in catalogue may supply
// field indices. Sample folders and comparison reports never change this list.
public sealed class AppearanceSlider
{
    internal static IReadOnlyList<AppearanceSlider> Catalogue { get; } = [];

    internal V260CreationOption Option { get; }
    internal int Index { get; }
    public string Label { get; }
    public int Minimum { get; }
    public int Maximum { get; }
    public int Default { get; }

    internal AppearanceSlider(V260CreationOption option, string label, int index, int minimum, int maximum)
    {
        if (index is < 0 or >= V260Appearance.StructureSize || minimum < 0 || maximum > 255 || minimum >= maximum)
            throw new ArgumentException("Invalid facial slider definition.");
        Option = option;
        Label = label;
        Index = index;
        Minimum = minimum;
        Maximum = maximum;
        Default = V260Appearance.FromDraft(option.Draft)!.SlotData[V260Appearance.StructureOffset + index];
        if (Default < minimum || Default > maximum)
            throw new ArgumentException("The preset value falls outside the slider range.");
    }
}

public sealed class AppearanceEdits
{
    public static AppearanceEdits Empty { get; } = new(ImmutableDictionary<AppearanceSlider, int>.Empty);
    private readonly ImmutableDictionary<AppearanceSlider, int> _values;
    private AppearanceEdits(ImmutableDictionary<AppearanceSlider, int> values) => _values = values;
    public bool IsEmpty => _values.IsEmpty;
    public int ValueFor(AppearanceSlider slider) => _values.GetValueOrDefault(slider, slider.Default);
    public string Summary => string.Join(" · ", _values.OrderBy(p => p.Key.Index)
        .Select(p => $"{p.Key.Label} {p.Key.Default} → {p.Value}"));

    public AppearanceEdits WithValue(AppearanceSlider slider, int value)
    {
        if (value < slider.Minimum || value > slider.Maximum)
            throw new ArgumentOutOfRangeException(nameof(value));
        var values = value == slider.Default ? _values.Remove(slider) : _values.SetItem(slider, value);
        return values.IsEmpty ? Empty : new(values);
    }

    internal void Apply(CharacterDraft draft, Span<byte> structure)
    {
        if (IsEmpty) return;
        var basis = draft.StartingOptions;
        foreach (var (slider, value) in _values)
        {
            if (slider.Option.Draft != basis || structure[slider.Index] != slider.Default)
                throw new InvalidDataException("The facial slider does not match the starting options.");
            structure[slider.Index] = checked((byte)value);
        }
    }
}
