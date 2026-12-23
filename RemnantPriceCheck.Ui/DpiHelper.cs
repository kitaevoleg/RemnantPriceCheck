using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using RemnantPriceCheck.Game;

namespace RemnantPriceCheck.Ui;

public static class DpiHelper
{
	private struct MonitorInfo
	{
		public int Size;

		public RECT Bounds;

		public RECT Work;

		public uint Flags;
	}

	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private static readonly nint HWND_TOPMOST = new IntPtr(-1);

	private const uint SWP_NOACTIVATE = 16u;

	private const uint SWP_SHOWWINDOW = 64u;

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint hwnd, uint flags);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromRect(ref RECT rect, uint flags);

	[DllImport("user32.dll")]
	private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint hwnd);

	public static Rectangle MonitorBounds(Rectangle region)
	{
		nint monitor;
		if (region.IsEmpty)
		{
			nint num = GameWindow.FindGameWindow();
			monitor = MonitorFromWindow((num != IntPtr.Zero && !IsIconic(num)) ? num : GetForegroundWindow(), 2u);
		}
		else
		{
			RECT rect = new RECT
			{
				Left = region.Left,
				Top = region.Top,
				Right = region.Right,
				Bottom = region.Bottom
			};
			monitor = MonitorFromRect(ref rect, 2u);
		}
		MonitorInfo info = new MonitorInfo
		{
			Size = Marshal.SizeOf<MonitorInfo>()
		};
		if (!GetMonitorInfoW(monitor, ref info))
		{
			throw new Win32Exception();
		}
		RECT bounds = info.Bounds;
		return Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
	}

	public static double GetScale(Window window)
	{
		nint handle = new WindowInteropHelper(window).Handle;
		if (handle != IntPtr.Zero)
		{
			uint dpiForWindow = GetDpiForWindow(handle);
			if (dpiForWindow != 0)
			{
				return (double)dpiForWindow / 96.0;
			}
		}
		return VisualTreeHelper.GetDpi(window).DpiScaleX;
	}

	public static Rect DipToPhysical(Window window, Rect dipRect)
	{
		GetWindowRect(new WindowInteropHelper(window).Handle, out var lpRect);
		double scale = GetScale(window);
		double x = (double)lpRect.Left + dipRect.Left * scale;
		double y = (double)lpRect.Top + dipRect.Top * scale;
		double width = dipRect.Width * scale;
		double height = dipRect.Height * scale;
		return new Rect(x, y, width, height);
	}

	public static void MovePhysical(Window window, int x, int y, int w, int h)
	{
		nint handle = new WindowInteropHelper(window).Handle;
		SetWindowPos(handle, HWND_TOPMOST, x, y, w, h, 16u);
		double scale = GetScale(window);
		window.Width = (double)w / scale;
		window.Height = (double)h / scale;
		SetWindowPos(handle, HWND_TOPMOST, x, y, w, h, 16u);
	}

	[DllImport("user32.dll")]
	private static extern uint GetDpiForWindow(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
