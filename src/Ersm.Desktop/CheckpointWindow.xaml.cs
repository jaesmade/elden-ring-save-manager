using System.IO;
using System.Text.Json;
using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class CheckpointWindow : Window
{
    private readonly Func<SaveSlot, string, string, BackupRecord> _save;
    public BackupRecord? Saved { get; private set; }

    public CheckpointWindow(BackupStore store, SaveView source, int slot)
        : this(source.Roster!, source.IsLocal ? source.Title : "Current save", (selected, label, notes) =>
            store.SaveCheckpoint(source.Sha256!, selected, label, notes))
    {
        Characters.SelectedValue = slot;
    }

    public CheckpointWindow(BackupStore store, BackupEntry source)
        : this(source.Roster!, $"Backup from {source.Record.CapturedUtc.ToLocalTime():g}", (selected, label, notes) =>
            store.SaveCheckpoint(source.Record, selected.Number, label, notes)) { }

    private CheckpointWindow(SaveRoster roster, string source, Func<SaveSlot, string, string, BackupRecord> save)
    {
        InitializeComponent();
        _save = save;
        SourceInfo.Text = $"{source}   ·   Steam ID {roster.SteamId}   ·   v{roster.Version}";
        Characters.ItemsSource = roster.Slots.Where(s => s.Character != null).Select(s => new SlotView(s));
        Characters.SelectedValuePath = "Slot.Number";
        Characters.SelectedIndex = 0;
        CheckpointLabel.TextChanged += (_, _) => Submit.IsEnabled = !string.IsNullOrWhiteSpace(CheckpointLabel.Text);
        Loaded += (_, _) => CheckpointLabel.Focus();
        Closing += (_, e) => e.Cancel = !Panel.IsEnabled;
    }

    private async void Save(object sender, RoutedEventArgs e)
    {
        if (Characters.SelectedItem is not SlotView character) return;
        string label = CheckpointLabel.Text, notes = Notes.Text;
        Panel.IsEnabled = false;
        Status.Text = "Verifying snapshot…";
        try
        {
            Saved = await Task.Run(() => _save(character.Slot, label, notes));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = $"Checkpoint failed. {ex.Message}";
        }
        finally { Panel.IsEnabled = true; }
        if (Saved != null) Close();
    }
}
