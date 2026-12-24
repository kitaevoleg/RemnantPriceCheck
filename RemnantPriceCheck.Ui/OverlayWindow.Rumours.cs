using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using RemnantPriceCheck.Scanning;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace RemnantPriceCheck.Ui;

public partial class OverlayWindow
{
    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    internal void RenderRumours(RumourPanel panel, Rectangle area)
    {
        _currentRegion = area;
        if (!IsVisible)
        {
            Show();
            SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, 0x11);
            SyncBounds();
        }
        if (DpiHelper.MonitorBounds(area) != _monitor) SyncBounds();
        var key = $"{area}|{panel.Left}|{panel.Right}|{panel.Top}|{panel.Summary}|{_config.BadgeFontSize}|{string.Join<Rumour>("|",panel.Rows)}";
        key += "|" + panel.Earlier;
        if (key == _lastSignature) return;
        _lastSignature = key;
        RootCanvas.Children.Clear();
        var stack = new StackPanel();
        var box = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(238,18,22,28)),
            BorderBrush = Brushes.DarkGoldenrod, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(12,6,12,10), Child = stack
        };
        double font = Math.Clamp(_config.BadgeFontSize,12,22);
        stack.Children.Add(new TextBlock { Text = panel.Summary, FontSize = font*.9,
            Foreground=Brushes.Wheat, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,3,0,5) });
        foreach (var row in panel.Rows)
        {
            var color = IslandWindow.Tier(row.Rating);
            stack.Children.Add(new TextBlock { Text = row.Rating + "   " + row.Name,
                Foreground = color, FontWeight = FontWeights.Bold, FontSize = font,
                Margin = new Thickness(0,5,0,1), MaxWidth = 340, TextWrapping = TextWrapping.Wrap });
            if (row.Rating != "?") stack.Children.Add(new TextBlock {
                Text = (row.Map.Length > 0 ? row.Map + "  ·  " : "") + row.Mods,
                Foreground = Brushes.WhiteSmoke, FontSize = font*.84, MaxWidth = 340, TextWrapping = TextWrapping.Wrap });
        }
        if (panel.Earlier.Length > 0)
            stack.Children.Add(new TextBlock {
                Text = "Ранее в области (сброс F7)\n" + panel.Earlier,
                FontSize = font*.8, Foreground = Brushes.Silver, Margin = new Thickness(0,10,0,0),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
        box.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
        if (box.DesiredSize.Height * _dpiScale > area.Height)
        {
            double fit = area.Height / (box.DesiredSize.Height * _dpiScale);
            box.LayoutTransform = new ScaleTransform(fit,fit);
            box.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
        }
        double w = box.DesiredSize.Width * _dpiScale, h = box.DesiredSize.Height * _dpiScale;
        double gap = area.Height * .055;
        double x = panel.Left > area.Width-panel.Right ? panel.Left-gap-w : panel.Right+gap;
        Canvas.SetLeft(box,(area.Left-_monitor.Left+Math.Clamp(x,0,Math.Max(0,area.Width-w)))/_dpiScale);
        Canvas.SetTop(box,(area.Top-_monitor.Top+Math.Clamp(panel.Top,0,Math.Max(0,area.Height-h)))/_dpiScale);
        RootCanvas.Children.Add(box);
        BringToTopZOrder();
    }
}
