using System.Windows;
using Ersm.Core;

namespace Ersm.Desktop;

public partial class AddGearWindow : Window
{
    private sealed record Row(GearOption Item, bool Owned)
    {
        public string Type => Item.MaxUpgrade switch
        {
            25 => "Standard · max +25",
            10 => "Somber · max +10",
            _ => Item.Kind == EquipmentKind.Hand ? "Fixed level" : Item.Kind.ToString()
        };
        public string Detail => $"ID {Item.Id & 0x0FFFFFFF}   ·   {Item.Content}" +
            (Item.IsLegendary ? Owned ? "   ·   Legendary   ·   Owned" : "   ·   Legendary" : "");
    }

    public GearOption? Choice => (Choices.SelectedItem as Row)?.Item;
    public bool IncludeMissing { get; private set; }

    public AddGearWindow(EquipmentDraft gear)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        var missing = gear.MissingLegendaryArmaments;
        var rows = gear.Catalog.Select(o => new Row(o, o.IsLegendary && !missing.Contains(o))).ToArray();
        Progress.Text = $"Legendary armaments   ·   {gear.LegendaryCount}/9 recorded";
        AddMissing.Content = missing.Count == 0 ? "All owned" : $"Add missing ({missing.Count})";
        AddMissing.IsEnabled = missing.Count > 0;
        Category.SelectionChanged += (_, _) => Filter();
        Search.TextChanged += (_, _) => Filter();
        Choices.SelectionChanged += (_, _) =>
        {
            Add.IsEnabled = Choice != null;
            LegendaryNotice.Visibility = Choice?.IsLegendary == true ? Visibility.Visible : Visibility.Collapsed;
        };
        Loaded += (_, _) => Search.Focus();
        Filter();

        void Filter()
        {
            EquipmentKind? kind = Category.SelectedIndex switch
            {
                1 => EquipmentKind.Hand, 2 => EquipmentKind.Head, 3 => EquipmentKind.Chest,
                4 => EquipmentKind.Arms, 5 => EquipmentKind.Legs, _ => null
            };
            string query = Search.Text.Trim();
            AddMissing.Visibility = Legendary.IsSelected && query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            var matches = rows.Where(r => (kind == null || r.Item.Kind == kind)
                && (!Legendary.IsSelected || r.Item.IsLegendary)
                && (r.Item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || r.Detail.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
            Choices.ItemsSource = matches;
            Choices.SelectedItem = matches.FirstOrDefault();
            Add.IsEnabled = Choice != null;
            Empty.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (Choice != null) Choices.ScrollIntoView(Choices.SelectedItem);
            Count.Text = matches.Length == 1 ? "1 item" : $"{matches.Length:N0} items";
        }
    }

    private void Accept(object sender, RoutedEventArgs e)
    {
        if (Choice != null) DialogResult = true;
    }

    private void AcceptMissing(object sender, RoutedEventArgs e)
    {
        IncludeMissing = true;
        DialogResult = true;
    }
}
