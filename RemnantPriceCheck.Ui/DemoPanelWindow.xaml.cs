using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace RemnantPriceCheck.Ui;

public partial class DemoPanelWindow : Window, IComponentConnector
{
	private static readonly (string Label, string Color)[] DemoRows = new (string, string)[10]
	{
		("3x Chaos Orb", "#D9A441"),
		("1x Divine Orb", "#F3E27B"),
		("12x Orb of Alchemy", "#B47AE0"),
		("2x Uncut Skill Gem (Level 15)", "#54C8E8"),
		("1x Uncut Spirit Gem (Level 18)", "#54C8E8"),
		("4x Thaumaturgic Flux (Level 17)", "#9BC4E2"),
		("1x Expedition Logbook", "#D4B483"),
		("6x Runic Alloy", "#C8CCD0"),
		("2x Verisium", "#7BD9C0"),
		("Adept Rune x2", "#D0C8FF")
	};

	private const uint SWP_NOMOVE = 2u;

	private const uint SWP_NOSIZE = 1u;

	private const uint SWP_NOACTIVATE = 16u;

	public DemoPanelWindow()
	{
		InitializeComponent();
		PopulateRows();
		Left = 60.0;
		Top = 30.0;
	}

	public void PlaceAtTopLeftWithoutFocus()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero)
		{
			SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 19u);
		}
	}

	private void PopulateRows()
	{
		RowsPanel.Children.Clear();
		(string, string)[] demoRows = DemoRows;
		for (int i = 0; i < demoRows.Length; i++)
		{
			(string, string) tuple = demoRows[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			Grid grid = new Grid
			{
				Height = 52.0,
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(190.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Margin = new Thickness(14.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			SolidColorBrush background = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(item2));
			for (int j = 0; j < 3; j++)
			{
				stackPanel.Children.Add(new Border
				{
					Width = 34.0,
					Height = 34.0,
					Margin = new Thickness(2.0, 0.0, 2.0, 0.0),
					Background = background,
					CornerRadius = new CornerRadius(3.0),
					BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 20, 16)),
					BorderThickness = new Thickness(1.0),
					Child = new TextBlock
					{
						Text = ((j == 0) ? "✦" : "ᚱ"),
						Foreground = System.Windows.Media.Brushes.Black,
						FontSize = 18.0,
						HorizontalAlignment = HorizontalAlignment.Center,
						VerticalAlignment = VerticalAlignment.Center
					}
				});
			}
			grid.Children.Add(stackPanel);
			TextBlock element = new TextBlock
			{
				Text = item,
				FontFamily = new System.Windows.Media.FontFamily("Georgia"),
				FontSize = 19.0,
				Foreground = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(item2)),
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(element, 1);
			grid.Children.Add(element);
			RowsPanel.Children.Add(grid);
		}
	}

	public Rectangle GetListScreenRectPhysical()
	{
		UpdateLayout();
		ListArea.UpdateLayout();
		System.Windows.Point point = ListArea.PointToScreen(new System.Windows.Point(0.0, 0.0));
		System.Windows.Point point2 = ListArea.PointToScreen(new System.Windows.Point(ListArea.ActualWidth, ListArea.ActualHeight));
		return Rectangle.FromLTRB((int)Math.Round(point.X), (int)Math.Round(point.Y), (int)Math.Round(point2.X), (int)Math.Round(point2.Y));
	}

	private void ToggleListBtn_Click(object sender, RoutedEventArgs e)
	{
		bool flag = RowsPanel.Visibility == Visibility.Visible;
		RowsPanel.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		ToggleListBtn.Content = (flag ? "Показать список" : "Скрыть список");
	}

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}

