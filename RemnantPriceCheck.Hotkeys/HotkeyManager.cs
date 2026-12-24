using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RemnantPriceCheck.Hotkeys;

public sealed class HotkeyManager : IDisposable
{
	public const int IdCalibrate = 1;

	public const int IdToggleScan = 2;

	public const int IdDebug = 3;

	public const int IdDismiss = 4;
    public const int IdNewArea = 5;

    public bool EnableAreaKey(bool enabled)
    {
        if (enabled && !_registered.Contains(IdNewArea))
        {
            if (!RegisterHotKey(_hwnd, IdNewArea, MOD_NOREPEAT, 118)) return false;
            _registered.Add(IdNewArea);
        }
        if (!enabled && _registered.Remove(IdNewArea)) UnregisterHotKey(_hwnd,IdNewArea);
        return true;
    }

	private const uint WM_HOTKEY = 786u;

	private const uint MOD_NOREPEAT = 16384u;

	private readonly HwndSource _source;

	private readonly nint _hwnd;

	private readonly List<int> _registered = new List<int>();

	public event Action<int>? HotkeyPressed;

	public HotkeyManager(Window window)
	{
		_hwnd = new WindowInteropHelper(window).Handle;
		if (_hwnd == IntPtr.Zero)
		{
			window.Show();
			_hwnd = new WindowInteropHelper(window).Handle;
		}
		_source = HwndSource.FromHwnd(_hwnd);
		_source.AddHook(WndProc);
		Register(window, 1, 115u, "F4");
		Register(window, 2, 116u, "F5");
		Register(window, 3, 114u, "F3");
		Register(window, 4, 117u, "F6");
	}

	private void Register(Window window, int id, uint key, string label)
	{
		if (RegisterHotKey(_hwnd, id, 16384u, key))
		{
			_registered.Add(id);
		}
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if ((long)msg == 786)
		{
			handled = true;
			HotkeyPressed?.Invoke(((IntPtr)wParam).ToInt32());
		}
		return IntPtr.Zero;
	}

	public void Dispose()
	{
		foreach (int item in _registered)
		{
			UnregisterHotKey(_hwnd, item);
		}
		_source.RemoveHook(WndProc);
	}

	[DllImport("user32.dll")]
	private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(nint hWnd, int id);
}
