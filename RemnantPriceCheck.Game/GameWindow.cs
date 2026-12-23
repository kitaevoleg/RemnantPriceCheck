using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace RemnantPriceCheck.Game;

public static class GameWindow
{
	private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct POINT
	{
		public int X;

		public int Y;
	}

	private static nint _cachedHwnd = IntPtr.Zero;

	private const uint GA_ROOT = 2u;

	public static string? CachedProcessName { get; private set; }

	public static nint FindGameWindow()
	{
		if (_cachedHwnd != IntPtr.Zero && IsWindow(_cachedHwnd) && IsWindowVisible(_cachedHwnd))
		{
			return _cachedHwnd;
		}
		_cachedHwnd = IntPtr.Zero;
		Process[] processes = Process.GetProcesses();
		foreach (Process process in processes)
		{
			try
			{
				if (process.ProcessName.StartsWith("pathofexile", StringComparison.OrdinalIgnoreCase) && process.MainWindowHandle != IntPtr.Zero && IsWindowVisible(process.MainWindowHandle))
				{
					_cachedHwnd = process.MainWindowHandle;
					CachedProcessName = process.ProcessName;
					return _cachedHwnd;
				}
			}
			catch
			{
			}
			finally
			{
				process.Dispose();
			}
		}
		EnumWindows((nint hWnd, nint _) =>
		{
			if (!IsWindowVisible(hWnd))
			{
				return true;
			}
			int windowTextLength = GetWindowTextLength(hWnd);
			if (windowTextLength <= 0)
			{
				return true;
			}
			StringBuilder stringBuilder = new StringBuilder(windowTextLength + 1);
			GetWindowText(hWnd, stringBuilder, stringBuilder.Capacity);
			string text = stringBuilder.ToString();
			if (text.Contains("Path of Exile", StringComparison.OrdinalIgnoreCase))
			{
				_cachedHwnd = hWnd;
				CachedProcessName = text;
				return false;
			}
			return true;
		}, IntPtr.Zero);
		return _cachedHwnd;
	}

	public static Rectangle? GetClientScreenRect(nint hWnd)
	{
		if (hWnd == IntPtr.Zero || !IsWindow(hWnd))
		{
			return null;
		}
		if (!GetClientRect(hWnd, out var lpRect))
		{
			return null;
		}
		POINT lpPoint = new POINT
		{
			X = 0,
			Y = 0
		};
		if (!ClientToScreen(hWnd, ref lpPoint))
		{
			return null;
		}
		int num = lpRect.Right - lpRect.Left;
		int num2 = lpRect.Bottom - lpRect.Top;
		if (num <= 0 || num2 <= 0)
		{
			return null;
		}
		return Rectangle.FromLTRB(lpPoint.X, lpPoint.Y, lpPoint.X + num, lpPoint.Y + num2);
	}

	public static bool IsForeground(nint gameHwnd)
	{
		if (gameHwnd == IntPtr.Zero)
		{
			return false;
		}
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == IntPtr.Zero)
		{
			return false;
		}
		return GetAncestor(foregroundWindow, 2u) == GetAncestor(gameHwnd, 2u);
	}

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint hWnd);

	[DllImport("user32.dll")]
	private static extern int GetWindowTextLength(nint hWnd);

	[DllImport("user32.dll")]
	private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

	[DllImport("user32.dll")]
	private static extern bool GetClientRect(nint hWnd, out RECT lpRect);

	[DllImport("user32.dll")]
	private static extern bool ClientToScreen(nint hWnd, ref POINT lpPoint);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern nint GetAncestor(nint hwnd, uint gaFlags);
}
