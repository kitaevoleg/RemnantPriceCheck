using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace RemnantPriceCheck.Game;

public static class GameWindow
{
    private static IntPtr _cachedHwnd = IntPtr.Zero;

    public static string? CachedProcessName { get; private set; }

    public static IntPtr FindGameWindow()
    {
        if (_cachedHwnd != IntPtr.Zero && IsWindow(_cachedHwnd) && IsWindowVisible(_cachedHwnd))
            return _cachedHwnd;

        _cachedHwnd = IntPtr.Zero;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.ProcessName.StartsWith("pathofexile", StringComparison.OrdinalIgnoreCase) &&
                    p.MainWindowHandle != IntPtr.Zero && IsWindowVisible(p.MainWindowHandle))
                {
                    _cachedHwnd = p.MainWindowHandle;
                    CachedProcessName = p.ProcessName;
                    return _cachedHwnd;
                }
            }
            catch { }
            finally { p.Dispose(); }
        }

        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            int len = GetWindowTextLength(hWnd);
            if (len <= 0) return true;
            var sb = new StringBuilder(len + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            string title = sb.ToString();
            if (title.Contains("Path of Exile", StringComparison.OrdinalIgnoreCase))
            {
                _cachedHwnd = hWnd;
                CachedProcessName = title;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        return _cachedHwnd;
    }

    public static Rectangle? GetClientScreenRect(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return null;
        if (!GetClientRect(hWnd, out var rc)) return null;
        var pt = new POINT { X = 0, Y = 0 };
        if (!ClientToScreen(hWnd, ref pt)) return null;
        int w = rc.Right - rc.Left;
        int h = rc.Bottom - rc.Top;
        if (w <= 0 || h <= 0) return null;
        return Rectangle.FromLTRB(pt.X, pt.Y, pt.X + w, pt.Y + h);
    }

    public static bool IsForeground(IntPtr gameHwnd)
    {
        if (gameHwnd == IntPtr.Zero) return false;
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        return GetAncestor(fg, GA_ROOT) == GetAncestor(gameHwnd, GA_ROOT);
    }

    private const uint GA_ROOT = 2;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
}
