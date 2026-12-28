using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class AddGearWindow : Window
{
    private sealed record Row(GearOption Item, string? Ownership, bool Blocked)
    {
        public string Type => Item.MaxUpgrade switch
        {
            25 => "Standard · max +25",
            10 => "Somber · max +10",
            _ => Item.Kind == EquipmentKind.Hand ? "Fixed level" : Item.Kind.ToString()
        };
        public string Detail => $"ID {Item.Id & 0x0FFFFFFF}   ·   {Item.Content}" +
            (Item.IsLegendary ? "   ·   Legendary" : "") + (Ownership == null ? "" : $"   ·   {Ownership}");
    }

    public GearOption? Choice => (Choices.SelectedItem as Row)?.Item;
    public bool IncludeMissing { get; private set; }

    public AddGearWindow(EquipmentDraft gear, EquipmentPiece? replace = null)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        if (replace != null)
        {
            Title = "ERSM  •  Replace talisman";
            Heading.Text = "Replace talisman";
            Instructions.Text = $"Replace {replace.Name} in {replace.Location}. The original copy will be removed.";
            Category.Visibility = Visibility.Collapsed;
            SearchHint.Text = "Search talismans by name, ID or expansion";
        }

        var weapons = gear.MissingLegendaryArmaments;
        var talismans = gear.MissingLegendaryTalismans;
        var carried = gear.Pieces.Where(p => p.Kind == EquipmentKind.Talisman && !p.Stored).Select(p => p.Id).ToHashSet();
        var stored = gear.Pieces.Where(p => p.Kind == EquipmentKind.Talisman && p.Stored).Select(p => p.Id).ToHashSet();
        var rows = gear.Catalog.Where(o => replace == null || o.Kind == EquipmentKind.Talisman).Select(o =>
        {
            if (o.Kind != EquipmentKind.Talisman)
                return new Row(o, o.IsLegendary && !weapons.Contains(o) ? "Owned" : null, false);
            uint id = o.Id & 0x0FFFFFFF;
            bool blocked = (replace?.Stored == true ? stored : carried).Contains(id);
            string? label = blocked ? (replace?.Stored == true ? "Stored" : "Carried")
                : stored.Contains(id) ? "Stored" : carried.Contains(id) ? "Carried" : null;
            return new Row(o, label, blocked);
        }).ToArray();
        Category.SelectionChanged += (_, _) => Filter();
        Search.TextChanged += (_, _) => Filter();
        Choices.SelectionChanged += (_, _) => ShowSelection();
        Loaded += (_, _) => Search.Focus();
        Filter();

        void ShowSelection()
        {
            var row = Choices.SelectedItem as Row;
            Add.IsEnabled = row is { Blocked: false };
            Add.Content = row?.Blocked == true ? "Already owned" : replace == null ? "Add to inventory" : "Replace talisman";
            bool legendary = Choice?.IsLegendary == true;
            LegendaryNotice.Visibility = legendary ? Visibility.Visible : Visibility.Collapsed;
            if (!legendary) return;
            bool isTalisman = Choice!.Kind == EquipmentKind.Talisman;
            Progress.Text = isTalisman
                ? $"Legendary talismans   ·   {gear.LegendaryTalismanCount}/8 recorded"
                : $"Legendary armaments   ·   {gear.LegendaryCount}/9 recorded";
            int count = isTalisman ? talismans.Count : weapons.Count;
            AddMissing.Content = count == 0 ? "All owned" : $"Add missing ({count})";
            AddMissing.IsEnabled = count > 0;
        }

        void Filter()
        {
            EquipmentKind? kind = Category.SelectedIndex switch
            {
                1 or 6 => EquipmentKind.Hand, 2 => EquipmentKind.Head, 3 => EquipmentKind.Chest,
                4 => EquipmentKind.Arms, 5 => EquipmentKind.Legs, 7 or 8 => EquipmentKind.Talisman, _ => null
            };
            string query = Search.Text.Trim();
            bool legendary = Legendary.IsSelected || LegendaryTalismans.IsSelected;
            AddMissing.Visibility = legendary && query.Length == 0 && replace == null ? Visibility.Visible : Visibility.Collapsed;
            var matches = rows.Where(r => (kind == null || r.Item.Kind == kind)
                && (!legendary || r.Item.IsLegendary)
                && (r.Item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || r.Detail.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
            Choices.ItemsSource = matches;
            Choices.SelectedItem = matches.FirstOrDefault();
            ShowSelection();
            Empty.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (Choice != null) Choices.ScrollIntoView(Choices.SelectedItem);
            Count.Text = matches.Length == 1 ? "1 item" : $"{matches.Length:N0} items";
        }
    }

    private void Accept(object sender, RoutedEventArgs e)
    {
        if (Add.IsEnabled && Choice != null) DialogResult = true;
    }

    private void AcceptMissing(object sender, RoutedEventArgs e)
    {
        IncludeMissing = true;
        DialogResult = true;
    }
}
