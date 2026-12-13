using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class RecoveryWindow : Window
{
    public RecoveryWindow(RecoveryPreview preview)
    {
        InitializeComponent();
        SourceInfo.Text = $"Steam ID   {preview.Source.SteamId}   ·   Backup from {preview.Source.CapturedUtc.ToLocalTime():F}";
        Notice.Text = preview.Before == null ? "No previous save exists at this location."
            : preview.UnverifiedCopy != null ? $"Current file could not be verified. Raw bytes preserved at {preview.UnverifiedCopy}"
            : preview.Current?.Version != preview.Incoming.Version ? "The current and backup save versions differ."
            : "Whole-save recovery would replace all ten slots, including empty slots, and shared settings.";
        Slots.ItemsSource = preview.Incoming.Slots.Select((slot, i) => new
        {
            Number = slot.Number.ToString("D2"),
            Current = preview.Current == null ? "Unavailable" : Describe(preview.Current.Slots[i]),
            Incoming = Describe(slot)
        });
    }

    private static string Describe(SaveSlot slot)
    {
        var row = new SlotView(slot);
        return row.Empty ? row.Name : $"{row.Name}  ·  Lv. {row.Level}  ·  {row.Playtime}";
    }

    private void ChooseExport(object sender, RoutedEventArgs e) => DialogResult = true;
}
