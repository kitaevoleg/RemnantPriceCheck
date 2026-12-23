using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RemnantPriceCheck.Hotkeys;

public sealed class HotkeyManager : IDisposable
{
    public const int IdCalibrate = 1; // F4
    public const int IdToggleScan = 2; // F5
    public const int IdDebug = 3; // F3
    public const int IdDismiss = 4; // F6

    private const uint WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;

    private readonly HwndSource _source;
    private readonly IntPtr _hwnd;
    private readonly List<int> _registered = new();

    public event Action<int>? HotkeyPressed;

    public HotkeyManager(Window window)
    {
        _hwnd = new WindowInteropHelper(window).Handle;
        if (_hwnd == IntPtr.Zero)
        {
            window.Show();
            _hwnd = new WindowInteropHelper(window).Handle;
        }
        _source = HwndSource.FromHwnd(_hwnd)!;
        _source.AddHook(WndProc);
        Register(window, IdCalibrate, 0x73, "F4");
        Register(window, IdToggleScan, 0x74, "F5");
        Register(window, IdDebug, 0x72, "F3");
        Register(window, IdDismiss, 0x75, "F6");
    }

    private void Register(Window window, int id, uint key, string label)
    {
        if (RegisterHotKey(_hwnd, id, MOD_NOREPEAT, key)) _registered.Add(id);
        else System.Diagnostics.Debug.WriteLine($"Hotkey {label} registration failed.");
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            handled = true;
            HotkeyPressed?.Invoke(wParam.ToInt32());
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        foreach (int id in _registered) UnregisterHotKey(_hwnd, id);
        _source.RemoveHook(WndProc);
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
