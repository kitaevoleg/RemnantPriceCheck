using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RemnantPriceCheck.Ui;

public static class DpiHelper
{
    public static double GetScale(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd != IntPtr.Zero)
        {
            uint dpi = GetDpiForWindow(hwnd);
            if (dpi > 0) return dpi / 96.0;
        }
        var d = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        return d.DpiScaleX;
    }

    public static Rect DipToPhysical(Window window, Rect dipRect)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        GetWindowRect(hwnd, out var rc);
        double s = GetScale(window);
        double l = rc.Left + dipRect.Left * s;
        double t = rc.Top + dipRect.Top * s;
        double w = dipRect.Width * s;
        double h = dipRect.Height * s;
        return new Rect(l, t, w, h);
    }

    public static void MovePhysical(Window window, int x, int y, int w, int h)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        double s = GetScale(window);
        window.Width = w / s;
        window.Height = h / s;
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
}
