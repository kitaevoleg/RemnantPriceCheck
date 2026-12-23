using System.Runtime.InteropServices;
using Color = System.Windows.Media.Color;
using Rectangle = System.Drawing.Rectangle;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;

namespace RemnantPriceCheck.Ui;

public partial class OverlayWindow : Window
{
    private AppConfig _config;
    private string _lastSignature = "";
    private Rectangle _currentRegion;
    private double _dpiScale = 1.0;

    public OverlayWindow(AppConfig config)
    {
        _config = config;
        InitializeComponent();
        SourceInitialized += (_, _) => ConfigureWindow();
        Loaded += (_, _) =>
        {
            _dpiScale = DpiHelper.GetScale(this);
            SyncBounds();
        };
        DpiChanged += (_, _) =>
        {
            _dpiScale = DpiHelper.GetScale(this);
            SyncBounds();
            _lastSignature = "";
        };
    }

    private void ConfigureWindow()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        const int GWL_EXSTYLE = -20;
        long ex = GetWindowLongPtrW(hwnd, GWL_EXSTYLE).ToInt64();
        const long WS_EX_TRANSPARENT = 0x20L;
        const long WS_EX_NOACTIVATE = 0x08000000L;
        const long WS_EX_TOOLWINDOW = 0x80L;
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
    }

    public void SyncBounds()
    {
        int vx = (int)SystemParameters.VirtualScreenLeft;
        int vy = (int)SystemParameters.VirtualScreenTop;
        int vw = (int)SystemParameters.VirtualScreenWidth;
        int vh = (int)SystemParameters.VirtualScreenHeight;
        DpiHelper.MovePhysical(this, vx, vy, vw, vh);
        _dpiScale = DpiHelper.GetScale(this);
    }

    private DateTime _lastZOrderBoost = DateTime.MinValue;

    public void BringToTopZOrder()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    public void Render(OverlaySnapshot snap, Rectangle region)
    {
        _currentRegion = region;
        if (DateTime.UtcNow - _lastZOrderBoost > TimeSpan.FromSeconds(2))
        {
            _lastZOrderBoost = DateTime.UtcNow;
            BringToTopZOrder();
        }
        string sig = BuildSignature(snap, region);
        if (sig == _lastSignature) return;
        _lastSignature = sig;

        RootCanvas.Children.Clear();

        double originX = SystemParameters.VirtualScreenLeft;
        double originY = SystemParameters.VirtualScreenTop;
        double s = _dpiScale;

        double ToX(double physX) => (physX - originX) / s;
        double ToY(double physY) => (physY - originY) / s;

        var normalFont = new FontFamily("Segoe UI");
        var monoFont = new FontFamily("Consolas");

        if (snap.Visible)
        {
            DrawBadgesAndSummary(snap, region, ToX, ToY, normalFont, monoFont, s);
        }

        if (DebugModeActive)
        {
            DrawDebugOverlay(snap, region, ToX, ToY, monoFont);
        }
    }

    private void DrawBadgesAndSummary(OverlaySnapshot snap, Rectangle region, Func<double, double> ToX, Func<double, double> ToY, FontFamily normalFont, FontFamily monoFont, double s)
    {
        decimal totalEx = 0m, totalDiv = 0m;
        int pricedCount = 0;
        foreach (var r in snap.Rows)
        {
            if (!r.HasPrice) continue;
            totalEx += r.TotalExalted;
            totalDiv += r.TotalDivine;
            pricedCount++;
        }

        string summaryText = snap.Reading
            ? "Чтение наград…"
            : $"Σ: {FormatEx(totalEx)} ex  ·  {FormatDiv(totalDiv)} div";

        var sumBlock = new TextBlock
        {
            FontFamily = normalFont,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xE1, 0x8C)),
        };
        sumBlock.Inlines.Add(new Run(summaryText));
        sumBlock.Inlines.Add(new Run(snap.Reading ? "" : $"   ({pricedCount} предм.)")
        {
            FontSize = 12,
            FontWeight = FontWeights.Normal,
            Foreground = new SolidColorBrush(Color.FromRgb(0xC0, 0xC0, 0xC0))
        });

        var sumBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(230, 22, 20, 16)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xC8, 0xA0, 0x40)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 4, 10, 4),
            Child = sumBlock
        };
        Canvas.SetLeft(sumBorder, ToX(region.Left));
        Canvas.SetTop(sumBorder, ToY(region.Top - 42));
        RootCanvas.Children.Add(sumBorder);

        // Row price badges
        double nextTopPhys = region.Top - 6;
        double anchorXPhys = _config.DrawInsideRegion
            ? region.Right - _config.OverlayOffsetX
            : region.Right + _config.OverlayOffsetX;

        foreach (var row in snap.Rows.OrderBy(r => r.CenterY))
        {
            if (!row.HasPrice) continue;

            var tb = new TextBlock
            {
                FontFamily = monoFont,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = PriceBrush(row),
                TextWrapping = TextWrapping.NoWrap,
            };

            string main;
            if (row.MultiplierExplicit && row.Multiplier > 1)
            {
                main = row.TotalDivine >= 1m
                    ? $"{FormatDiv(row.TotalDivine)} div"
                    : $"{FormatEx(row.TotalExalted)} ex";
            }
            else
            {
                main = row.DivineUnit >= 1m
                    ? $"{FormatDiv(row.DivineUnit)} div"
                    : $"{FormatEx(row.ExaltedUnit)} ex";
            }
            tb.Inlines.Add(new Run(main));

            if (row.MultiplierExplicit && row.Multiplier > 1)
            {
                string perUnit = row.DivineUnit >= 1m ? $"{FormatDiv(row.DivineUnit)} div" : $"{FormatEx(row.ExaltedUnit)} ex";
                tb.Inlines.Add(new Run($"  (шт. {perUnit})")
                {
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xB5, 0xB5, 0xB5))
                });
            }
            else if (row.DivineUnit >= 1m)
            {
                tb.Inlines.Add(new Run($"  ({FormatEx(row.ExaltedUnit)} ex)")
                {
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xB5, 0xB5, 0xB5))
                });
            }

            if (_config.ShowMatchedNames)
            {
                tb.Inlines.Add(new Run("  " + row.MatchedName)
                {
                    FontFamily = normalFont,
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xD8))
                });
            }

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(215, 18, 20, 24)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 90, 90, 100)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 2, 8, 2),
                Child = tb
            };

            // Measure to position right-aligned when DrawInsideRegion is enabled.
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double badgeWPhys = border.DesiredSize.Width * s;
            double badgeHPhys = Math.Max(28, border.DesiredSize.Height * s);

            double topPhys = Math.Max(nextTopPhys, region.Top + row.CenterY - badgeHPhys / 2);
            nextTopPhys = topPhys + badgeHPhys + 4;

            double leftPhys = _config.DrawInsideRegion
                ? anchorXPhys - badgeWPhys
                : anchorXPhys;

            Canvas.SetLeft(border, ToX(leftPhys));
            Canvas.SetTop(border, ToY(topPhys));
            RootCanvas.Children.Add(border);
        }
    }

    public bool DebugModeActive { get; set; }

    private void DrawDebugOverlay(OverlaySnapshot snap, Rectangle region, Func<double, double> toX, Func<double, double> toY, FontFamily monoFont)
    {
        AddBox(toX(region.Left), toY(region.Top), region.Width / _dpiScale, region.Height / _dpiScale,
            Color.FromRgb(0x40, 0xFF, 0x40), 1.5);

        double leftCutPhys = region.Width * _config.LeftCropFraction;
        double rightCutPhys = region.Width * _config.RightTrimFraction;
        AddBox(toX(region.Left + leftCutPhys), toY(region.Top), (region.Width - leftCutPhys - rightCutPhys) / _dpiScale, region.Height / _dpiScale,
            Color.FromRgb(0x40, 0xFF, 0xFF), 1);

        // Keep ONLY the two outer guide boxes near region borders; never draw lines/text over row text,
        // otherwise the next BitBlt frame captures its own overlay and OCR degrades from feedback.
        double labelsX = toX(_config.DrawInsideRegion ? region.Left + 4 : region.Right + 330);
        double labelY = toY(region.Top - 40);
        foreach (var line in snap.DebugLines)
        {
            var lbl = new TextBlock
            {
                Text = $"y={line.Top:F0}  {line.Text}",
                FontFamily = monoFont,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xA0, 0xFF)),
                Background = new SolidColorBrush(Color.FromArgb(215, 0, 0, 0)),
            };
            Canvas.SetLeft(lbl, labelsX);
            Canvas.SetTop(lbl, labelY);
            labelY += 20;
            RootCanvas.Children.Add(lbl);
        }

        var status = new TextBlock
        {
            Text = $"DEBUG  {snap.StatusText}  |  яркость={snap.MeanBrightness:F0}  |  линий OCR={snap.DebugLines.Count}",
            FontFamily = monoFont,
            FontSize = 12,
            Foreground = Brushes.Lime,
            Background = new SolidColorBrush(Color.FromArgb(210, 0, 0, 0)),
        };
        Canvas.SetLeft(status, toX(region.Left));
        Canvas.SetTop(status, toY(region.Bottom + 6));
        RootCanvas.Children.Add(status);
    }

    private void AddBox(double x, double y, double w, double h, Color color, double thickness)
    {
        var b = new Border
        {
            Width = w,
            Height = h,
            BorderBrush = new SolidColorBrush(color),
            BorderThickness = new Thickness(thickness),
        };
        Canvas.SetLeft(b, x);
        Canvas.SetTop(b, y);
        RootCanvas.Children.Add(b);
    }

    private string BuildSignature(OverlaySnapshot snap, Rectangle region)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(snap.Visible).Append('|').Append(snap.Reading).Append('|')
          .Append(DebugModeActive ? snap.MeanBrightness.ToString("F0") + "|" + snap.StatusText + "|" : "")
          .Append(region.Left).Append(',').Append(region.Top).Append(',').Append(region.Width).Append(',').Append(region.Height).Append('|')
          .Append(DebugModeActive).Append('|').Append(_config.DrawInsideRegion).Append('|')
          .Append(_config.OverlayOffsetX).Append('|').Append(_config.LeftCropFraction).Append('|')
          .Append(_config.ShowMatchedNames).Append('|');

        foreach (var r in snap.Rows)
            sb.Append(r.CenterY).Append(':').Append(r.HasPrice).Append(':').Append(r.ExaltedUnit).Append(':')
              .Append(r.DivineUnit).Append(':').Append(r.Multiplier).Append(':').Append(r.MultiplierExplicit)
              .Append(':').Append(r.MatchedName).Append(';');

        if (DebugModeActive)
            foreach (var l in snap.DebugLines)
                sb.Append(l.Left.ToString("F0")).Append(',').Append(l.Top.ToString("F0")).Append(':').Append(l.Text).Append(';');

        return sb.ToString();
    }

    public static string FormatEx(decimal v)
    {
        if (v >= 1000m) return v.ToString("0");
        if (v >= 100m) return v.ToString("0.#");
        if (v >= 10m) return v.ToString("0.#");
        return v.ToString("0.##");
    }

    public static string FormatDiv(decimal v) => v.ToString(v >= 100m ? "0" : "0.##");

    private static SolidColorBrush PriceBrush(PricedRow r)
    {
        if (r.DivineUnit >= 1m || r.ExaltedUnit >= 150m)
            return new SolidColorBrush(Color.FromRgb(0x7D, 0xF9, 0xFF)); // cyan for divine-tier
        if (r.ExaltedUnit >= 10m)
            return new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x6D)); // gold for notable exalts
        return new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xE8)); // clean white-grey for cheap
    }

    private void Window_Loaded(object sender, RoutedEventArgs e) => SyncBounds();

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
    }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}
