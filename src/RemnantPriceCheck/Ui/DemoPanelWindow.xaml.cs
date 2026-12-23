using System.Runtime.InteropServices;
using Color = System.Windows.Media.Color;
using Rectangle = System.Drawing.Rectangle;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace RemnantPriceCheck.Ui;

public partial class DemoPanelWindow : Window
{
    private static readonly (string Label, string Color)[] DemoRows =
    [
        ("3x Chaos Orb", "#D9A441"),
        ("1x Divine Orb", "#F3E27B"),
        ("12x Orb of Alchemy", "#B47AE0"),
        ("2x Uncut Skill Gem (Level 15)", "#54C8E8"),
        ("1x Uncut Spirit Gem (Level 18)", "#54C8E8"),
        ("4x Thaumaturgic Flux (Level 17)", "#9BC4E2"),
        ("1x Expedition Logbook", "#D4B483"),
        ("6x Runic Alloy", "#C8CCD0"),
        ("2x Verisium", "#7BD9C0"),
        ("Adept Rune x2", "#D0C8FF"),
    ];

    public DemoPanelWindow()
    {
        InitializeComponent();
        PopulateRows();

        Left = 60;
        Top = 30;
    }

    public void PlaceAtTopLeftWithoutFocus()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private void PopulateRows()
    {
        RowsPanel.Children.Clear();
        foreach (var (label, colorHex) in DemoRows)
        {
            var row = new Grid { Height = 52, Margin = new Thickness(0, 0, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Icon cluster on the left (to be cropped away by LeftCropFraction=0.30)
            var icons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
            for (int i = 0; i < 3; i++)
            {
                icons.Children.Add(new Border
                {
                    Width = 34,
                    Height = 34,
                    Margin = new Thickness(2, 0, 2, 0),
                    Background = brush,
                    CornerRadius = new CornerRadius(3),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x18, 0x14, 0x10)),
                    BorderThickness = new Thickness(1),
                    Child = new TextBlock
                    {
                        Text = i == 0 ? "✦" : "ᚱ",
                        Foreground = Brushes.Black,
                        FontSize = 18,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                });
            }
            row.Children.Add(icons);

            var nameTb = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Georgia"),
                FontSize = 19,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(nameTb, 1);
            row.Children.Add(nameTb);

            RowsPanel.Children.Add(row);
        }
    }

    public Rectangle GetListScreenRectPhysical()
    {
        UpdateLayout();
        ListArea.UpdateLayout();
        Point topLeft = ListArea.PointToScreen(new Point(0, 0));
        Point bottomRight = ListArea.PointToScreen(new Point(ListArea.ActualWidth, ListArea.ActualHeight));
        return Rectangle.FromLTRB(
            (int)Math.Round(topLeft.X), (int)Math.Round(topLeft.Y),
            (int)Math.Round(bottomRight.X), (int)Math.Round(bottomRight.Y));
    }

    private void ToggleListBtn_Click(object sender, RoutedEventArgs e)
    {
        bool visible = RowsPanel.Visibility == Visibility.Visible;
        RowsPanel.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        ToggleListBtn.Content = visible ? "Показать список" : "Скрыть список";
    }

    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
