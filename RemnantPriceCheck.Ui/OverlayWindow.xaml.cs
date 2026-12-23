using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace RemnantPriceCheck.Ui;

public partial class OverlayWindow : Window, IComponentConnector
{
	private AppConfig _config;

	private string _lastSignature = "";

	private Rectangle _currentRegion;

	private Rectangle _monitor;

	private double _dpiScale = 1.0;

	private DateTime _lastZOrderBoost = DateTime.MinValue;

	private const uint SWP_NOMOVE = 2u;

	private const uint SWP_NOSIZE = 1u;

	private const uint SWP_NOACTIVATE = 16u;

	public bool DebugModeActive { get; set; }

	public OverlayWindow(AppConfig config)
	{
		_config = config;
		InitializeComponent();
		SourceInitialized += (object? _, EventArgs _) =>
		{
			ConfigureWindow();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			_dpiScale = DpiHelper.GetScale(this);
			SyncBounds();
		};
		DpiChanged += (object _, DpiChangedEventArgs _) =>
		{
			_dpiScale = DpiHelper.GetScale(this);
			Dispatcher.InvokeAsync(SyncBounds);
			_lastSignature = "";
		};
	}

	private void ConfigureWindow()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		long num = ((IntPtr)GetWindowLongPtrW(handle, -20)).ToInt64();
		SetWindowLongPtrW(handle, -20, new IntPtr(num | 0x20 | 0x8000000 | 0x80));
	}

	public void SyncBounds()
	{
		_monitor = DpiHelper.MonitorBounds(_currentRegion);
		DpiHelper.MovePhysical(this, _monitor.X, _monitor.Y, _monitor.Width, _monitor.Height);
		_lastSignature = "";
		_dpiScale = DpiHelper.GetScale(this);
	}

	public void BringToTopZOrder()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero)
		{
			SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 19u);
		}
	}

	public void Render(OverlaySnapshot snap, Rectangle region)
	{
		_currentRegion = region;
		if (!region.IsEmpty && DpiHelper.MonitorBounds(region) != _monitor)
		{
			SyncBounds();
		}
		if (DateTime.UtcNow - _lastZOrderBoost > TimeSpan.FromSeconds(2L))
		{
			_lastZOrderBoost = DateTime.UtcNow;
			BringToTopZOrder();
		}
		string text = _config.ShowCurrencyIcons + "|" + ExaltedPerDivine + "|" + _config.BadgeFontSize + "|" + BuildSignature(snap, region);
		double originX;
		double originY;
		double s;
		if (!(text == _lastSignature))
		{
			_lastSignature = text;
			RootCanvas.Children.Clear();
			originX = _monitor.Left;
			originY = _monitor.Top;
			s = _dpiScale;
			System.Windows.Media.FontFamily normalFont = new System.Windows.Media.FontFamily("Segoe UI");
			System.Windows.Media.FontFamily monoFont = new System.Windows.Media.FontFamily("Consolas");
			if (snap.Visible)
			{
				DrawBadgesAndSummary(snap, region, ToX, ToY, normalFont, monoFont, s);
			}
			if (DebugModeActive)
			{
				DrawDebugOverlay(snap, region, ToX, ToY, monoFont);
			}
		}
		double ToX(double physX)
		{
			return (physX - originX) / s;
		}
		double ToY(double physY)
		{
			return (physY - originY) / s;
		}
	}

	public decimal ExaltedPerDivine { get; set; }
    private static readonly Lazy<ImageSource> ExaltedIcon = new(() => new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/exalted.png")));
    private static readonly Lazy<ImageSource> DivineIcon = new(() => new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/divine.png")));

    private void DrawBadgesAndSummary(OverlaySnapshot snap, Rectangle region, Func<double, double> ToX, Func<double, double> ToY, System.Windows.Media.FontFamily normalFont, System.Windows.Media.FontFamily monoFont, double s)
	{
		decimal v = 0m;
		decimal v2 = 0m;
		int num = 0;
		foreach (PricedRow row in snap.Rows)
		{
			if (row.HasPrice)
			{
				v += row.TotalExalted;
				v2 += row.TotalDivine;
				num++;
			}
		}
		string text = (snap.Reading ? "Чтение наград…" : $"Σ: {FormatEx(v)} ex  ·  {FormatDiv(v2)} div");
		TextBlock textBlock = new TextBlock
		{
			FontFamily = normalFont,
			FontSize = 15.0,
			FontWeight = FontWeights.Bold,
			Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 225, 140))
		};
		textBlock.Inlines.Add(new Run(text));
		textBlock.Inlines.Add(new Run(snap.Reading ? "" : $"   ({num} предм.)")
		{
			FontSize = 12.0,
			FontWeight = FontWeights.Normal,
			Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(192, 192, 192))
		});
		if (ExaltedPerDivine > 0)
            textBlock.Inlines.Add(new Run($"    │    1 div = {ExaltedPerDivine:0.##} ex") { Foreground = System.Windows.Media.Brushes.Wheat });
        Border element = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(230, 22, 20, 16)),
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(200, 160, 64)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(5.0),
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			Child = textBlock
		};
		Canvas.SetLeft(element, ToX(region.Left));
		Canvas.SetTop(element, Math.Max(0, ToY(region.Top) - 36));
		RootCanvas.Children.Add(element);
		double val = region.Top - 6;
		double num2 = (_config.DrawInsideRegion ? (region.Right - _config.OverlayOffsetX) : (region.Right + _config.OverlayOffsetX));
		var best = snap.Rows.Where(r => r.HasPrice).OrderByDescending(r => r.TotalExalted).ThenByDescending(r => r.TotalDivine).FirstOrDefault();
        double size = Math.Clamp(_config.BadgeFontSize, 10, 30);
        foreach (PricedRow item in snap.Rows.OrderBy((PricedRow r) => r.CenterY))
		{
			if (item.HasPrice)
			{
				bool winner = ReferenceEquals(item, best);
                TextBlock textBlock2 = new TextBlock
				{
					FontFamily = monoFont,
					FontSize = size, VerticalAlignment = VerticalAlignment.Center,
					FontWeight = FontWeights.Bold,
					Foreground = winner ? System.Windows.Media.Brushes.SpringGreen : System.Windows.Media.Brushes.LightGray,
					TextWrapping = TextWrapping.NoWrap
				};
				string text2;
				if (!item.MultiplierExplicit || item.Multiplier <= 1)
				{
					text2 = ((item.DivineUnit >= 1m) ? (FormatDiv(item.DivineUnit) + " div") : (FormatEx(item.ExaltedUnit) + " ex"));
				}
				else
				{
					text2 = ((item.TotalDivine >= 1m) ? (FormatDiv(item.TotalDivine) + " div") : (FormatEx(item.TotalExalted) + " ex"));
				}
				textBlock2.Inlines.Add(new Run(text2));
				if (item.MultiplierExplicit && item.Multiplier > 1)
				{
					string text3 = ((item.DivineUnit >= 1m) ? (FormatDiv(item.DivineUnit) + " div") : (FormatEx(item.ExaltedUnit) + " ex"));
					textBlock2.Inlines.Add(new Run("  (шт. " + text3 + ")")
					{
						FontSize = 12.0,
						FontWeight = FontWeights.Normal,
						Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(181, 181, 181))
					});
				}
				else if (item.DivineUnit >= 1m)
				{
					textBlock2.Inlines.Add(new Run("  (" + FormatEx(item.ExaltedUnit) + " ex)")
					{
						FontSize = 12.0,
						FontWeight = FontWeights.Normal,
						Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(181, 181, 181))
					});
				}
				if (_config.ShowMatchedNames)
				{
					textBlock2.Inlines.Add(new Run("  " + item.MatchedName)
					{
						FontFamily = normalFont,
						FontSize = 12.0,
						FontWeight = FontWeights.Normal,
						Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(216, 216, 216))
					});
				}
				var panel = new StackPanel { Orientation = Orientation.Horizontal };
                if (_config.ShowCurrencyIcons)
                    panel.Children.Add(new System.Windows.Controls.Image {
                        Source = item.TotalDivine >= 1m ? DivineIcon.Value : ExaltedIcon.Value, Width = size * 1.35, Height = size * 1.35,
                        Margin = new Thickness(0,0,6,0)
                    });
                panel.Children.Add(textBlock2);
                Border border = new Border
				{
					Background = new SolidColorBrush(winner ? System.Windows.Media.Color.FromArgb(245, 9, 43, 32) : System.Windows.Media.Color.FromArgb(234, 23, 25, 30)),
					BorderBrush = new SolidColorBrush(winner ? System.Windows.Media.Colors.MediumSeaGreen : System.Windows.Media.Color.FromArgb(180, 103, 107, 116)),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(8),
					Padding = new Thickness(10, 3, 10, 3),
					Child = panel
				};
				border.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
				double num3 = border.DesiredSize.Width * s;
				double num4 = Math.Max(28.0, border.DesiredSize.Height * s);
				double num5 = Math.Max(val, (double)(region.Top + item.CenterY) - num4 / 2.0);
				val = num5 + num4 + 4.0;
				double arg = (_config.DrawInsideRegion ? (num2 - num3) : num2);
				Canvas.SetLeft(border, ToX(arg));
				Canvas.SetTop(border, ToY(num5));
				RootCanvas.Children.Add(border);
			}
		}
	}

	private void DrawDebugOverlay(OverlaySnapshot snap, Rectangle region, Func<double, double> toX, Func<double, double> toY, System.Windows.Media.FontFamily monoFont)
	{
		AddBox(toX(region.Left), toY(region.Top), (double)region.Width / _dpiScale, (double)region.Height / _dpiScale, System.Windows.Media.Color.FromRgb(64, byte.MaxValue, 64), 1.5);
		double num = (double)region.Width * _config.LeftCropFraction;
		double num2 = (double)region.Width * _config.RightTrimFraction;
		AddBox(toX((double)region.Left + num), toY(region.Top), ((double)region.Width - num - num2) / _dpiScale, (double)region.Height / _dpiScale, System.Windows.Media.Color.FromRgb(64, byte.MaxValue, byte.MaxValue), 1.0);
		double length = toX(_config.DrawInsideRegion ? (region.Left + 4) : (region.Right + 330));
		double num3 = toY(region.Top - 40);
		foreach (OcrLineBox debugLine in snap.DebugLines)
		{
			TextBlock element = new TextBlock
			{
				Text = $"y={debugLine.Top:F0}  {debugLine.Text}",
				FontFamily = monoFont,
				FontSize = 11.0,
				Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 160, byte.MaxValue)),
				Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(215, 0, 0, 0))
			};
			Canvas.SetLeft(element, length);
			Canvas.SetTop(element, num3);
			num3 += 20.0;
			RootCanvas.Children.Add(element);
		}
		TextBlock element2 = new TextBlock
		{
			Text = $"DEBUG  {snap.StatusText}  |  яркость={snap.MeanBrightness:F0}  |  линий OCR={snap.DebugLines.Count}",
			FontFamily = monoFont,
			FontSize = 12.0,
			Foreground = System.Windows.Media.Brushes.Lime,
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(210, 0, 0, 0))
		};
		Canvas.SetLeft(element2, toX(region.Left));
		Canvas.SetTop(element2, toY(region.Bottom + 6));
		RootCanvas.Children.Add(element2);
	}

	private void AddBox(double x, double y, double w, double h, System.Windows.Media.Color color, double thickness)
	{
		Border element = new Border
		{
			Width = w,
			Height = h,
			BorderBrush = new SolidColorBrush(color),
			BorderThickness = new Thickness(thickness)
		};
		Canvas.SetLeft(element, x);
		Canvas.SetTop(element, y);
		RootCanvas.Children.Add(element);
	}

	private string BuildSignature(OverlaySnapshot snap, Rectangle region)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(snap.Visible).Append('|').Append(snap.Reading)
			.Append('|')
			.Append(DebugModeActive ? (snap.MeanBrightness.ToString("F0") + "|" + snap.StatusText + "|") : "")
			.Append(region.Left)
			.Append(',')
			.Append(region.Top)
			.Append(',')
			.Append(region.Width)
			.Append(',')
			.Append(region.Height)
			.Append('|')
			.Append(DebugModeActive)
			.Append('|')
			.Append(_config.DrawInsideRegion)
			.Append('|')
			.Append(_config.OverlayOffsetX)
			.Append('|')
			.Append(_config.LeftCropFraction)
			.Append('|')
			.Append(_config.ShowMatchedNames)
			.Append('|');
		foreach (PricedRow row in snap.Rows)
		{
			stringBuilder.Append(row.CenterY).Append(':').Append(row.HasPrice)
				.Append(':')
				.Append(row.ExaltedUnit)
				.Append(':')
				.Append(row.DivineUnit)
				.Append(':')
				.Append(row.Multiplier)
				.Append(':')
				.Append(row.MultiplierExplicit)
				.Append(':')
				.Append(row.MatchedName)
				.Append(';');
		}
		if (DebugModeActive)
		{
			foreach (OcrLineBox debugLine in snap.DebugLines)
			{
				stringBuilder.Append(debugLine.Left.ToString("F0")).Append(',').Append(debugLine.Top.ToString("F0"))
					.Append(':')
					.Append(debugLine.Text)
					.Append(';');
			}
		}
		return stringBuilder.ToString();
	}

	public static string FormatEx(decimal v)
	{
		if (v >= 1000m)
		{
			return v.ToString("0");
		}
		if (v >= 100m)
		{
			return v.ToString("0.#");
		}
		if (v >= 10m)
		{
			return v.ToString("0.#");
		}
		return v.ToString("0.##");
	}

	public static string FormatDiv(decimal v)
	{
		return v.ToString((v >= 100m) ? "0" : "0.##");
	}

	private static SolidColorBrush PriceBrush(PricedRow r)
	{
		if (r.DivineUnit >= 1m || r.ExaltedUnit >= 150m)
		{
			return new SolidColorBrush(System.Windows.Media.Color.FromRgb(125, 249, byte.MaxValue));
		}
		if (r.ExaltedUnit >= 10m)
		{
			return new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 230, 109));
		}
		return new SolidColorBrush(System.Windows.Media.Color.FromRgb(232, 232, 232));
	}

	private void Window_Loaded(object sender, RoutedEventArgs e)
	{
		SyncBounds();
	}

	protected override void OnClosed(EventArgs e)
	{
		base.OnClosed(e);
	}

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

	[DllImport("user32.dll")]
	private static extern nint GetWindowLongPtrW(nint hWnd, int nIndex);

	[DllImport("user32.dll")]
	private static extern nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);
}



