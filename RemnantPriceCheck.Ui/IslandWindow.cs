using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RemnantPriceCheck.Scanning;

namespace RemnantPriceCheck.Ui;

internal sealed class IslandWindow : Window
{
    internal static Brush Tier(string rating) => rating[0] switch
    {
        'S' => Brushes.Gold, 'A' => Brushes.LightGreen, 'B' => Brushes.LightSkyBlue,
        'F' => Brushes.Salmon, 'D' => Brushes.DarkGray, _ => Brushes.LightGray
    };

    public IslandWindow()
    {
        Title = "Rumours · Острова Атласа";
        Width = 860; Height = 680; MinWidth = 680; MinHeight = 390;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(20,23,29));
        Foreground = Brushes.WhiteSmoke;
        var root = new DockPanel { Margin = new Thickness(18) };
        Content = root;
        void Top(UIElement element) { DockPanel.SetDock(element,Dock.Top); root.Children.Add(element); }
        Top(new TextBlock { Text="Острова Атласа", FontSize=23, FontWeight=FontWeights.SemiBold });
        Top(new TextBlock { Text="Открыть при A+ или выше либо при четырёх экспедициях. Оценки ориентировочные.",
            Foreground=Brushes.Silver, Margin=new Thickness(0,6,0,12), TextWrapping=TextWrapping.Wrap });
        var filters = new StackPanel { Orientation=Orientation.Horizontal };
        Top(filters);
        var search = new TextBox { Width=185, Padding=new Thickness(5), ToolTip="Поиск по карте, слуху или награде" };
        var list = new StackPanel();
        var catalog = Rumours.Islands;
        string selected = "Все";
        Grid Row(string rank,string title,string hint,string kind,string reward,bool header=false)
        {
            var grid = new Grid { Background=header ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(31,35,43)),
                Margin=new Thickness(0,2,0,0) };
            foreach (int size in new[]{52,0,138,0})
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=size==0 ? new GridLength(1,GridUnitType.Star) : new GridLength(size) });
            void Cell(int index,string value,Brush brush,bool bold=false)
            {
                var cell = new TextBlock { Text=value, Foreground=brush, FontSize=14,
                    FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping=TextWrapping.Wrap,
                    Margin=new Thickness(8,8,4,8) };
                if (index==1 && hint.Length>0) cell.Inlines.Add(new System.Windows.Documents.Run("\n"+hint)
                    { FontSize=12, Foreground=Brushes.Silver, FontWeight=FontWeights.Normal });
                Grid.SetColumn(cell,index); grid.Children.Add(cell);
            }
            Cell(0,rank,header ? Brushes.Silver : Tier(rank),true);
            Cell(1,title,Brushes.Wheat,true);
            Cell(2,kind,kind=="Босс" ? Brushes.LightSalmon : Brushes.Silver);
            Cell(3,reward,Brushes.WhiteSmoke);
            return grid;
        }
        void Update()
        {
            list.Children.Clear();
            foreach (var r in catalog.Where(r => (selected=="Все" || selected==r.Kind) &&
                $"{r.Map} {r.Name} {r.Mods}".Contains(search.Text.Trim(),System.StringComparison.OrdinalIgnoreCase)))
                list.Children.Add(Row(r.Rating,r.Map,r.Name,r.Kind,r.Mods));
            if (list.Children.Count==0) list.Children.Add(new TextBlock { Text="Нет совпадений" });
        }
        foreach (string kind in new[]{"Все","Экспедиция","Босс","Уникальная карта"})
        {
            var button = new RadioButton { Content=kind, Foreground=Brushes.WhiteSmoke, VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(0,0,12,0), IsChecked=kind=="Все" };
            button.Checked += (_,_)=> { selected=kind; Update(); };
            filters.Children.Add(button);
        }
        filters.Children.Add(search);
        search.TextChanged += (_,_)=>Update();
        Top(Row("Ранг","Карта / слух","","Тип","Награда",true));
        root.Children.Add(new ScrollViewer { Content=list, VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        Update();
    }
}
