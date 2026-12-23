using System;
using System.Runtime.InteropServices;

namespace RemnantPriceCheck.Capture;

public static class ScreenCapture
{
	private const uint SRCCOPY = 13369376u;

	private const uint CAPTUREBLT = 1073741824u;

	private const uint DIB_RGB_COLORS = 0u;

	public static BgraImage Capture(int x, int y, int width, int height)
	{
		if (width <= 0 || height <= 0)
		{
			throw new ArgumentOutOfRangeException("width");
		}
		nint dC = GetDC(IntPtr.Zero);
		nint num = IntPtr.Zero;
		nint num2 = IntPtr.Zero;
		nint num3 = IntPtr.Zero;
		try
		{
			num = CreateCompatibleDC(dC);
			num2 = CreateCompatibleBitmap(dC, width, height);
			num3 = SelectObject(num, num2);
			if (!BitBlt(num, 0, 0, width, height, dC, x, y, 1087111200u))
			{
				throw new InvalidOperationException("BitBlt failed.");
			}
			byte[] array = new byte[width * height * 4];
			nint num4 = Marshal.AllocHGlobal(296);
			try
			{
				for (int i = 0; i < 296; i++)
				{
					Marshal.WriteByte(num4, i, 0);
				}
				Marshal.WriteInt32(num4, 0, 40);
				Marshal.WriteInt32(num4, 4, width);
				Marshal.WriteInt32(num4, 8, -height);
				Marshal.WriteInt16(num4, 12, 1);
				Marshal.WriteInt16(num4, 14, 32);
				Marshal.WriteInt32(num4, 16, 0);
				if (GetDIBits(num, num2, 0u, (uint)height, array, num4, 0u) == 0)
				{
					throw new InvalidOperationException("GetDIBits failed.");
				}
			}
			finally
			{
				Marshal.FreeHGlobal(num4);
			}
			for (int j = 3; j < array.Length; j += 4)
			{
				array[j] = byte.MaxValue;
			}
			return new BgraImage(width, height, array);
		}
		finally
		{
			if (num3 != IntPtr.Zero)
			{
				SelectObject(num, num3);
			}
			if (num2 != IntPtr.Zero)
			{
				DeleteObject(num2);
			}
			if (num != IntPtr.Zero)
			{
				DeleteDC(num);
			}
			if (dC != IntPtr.Zero)
			{
				ReleaseDC(IntPtr.Zero, dC);
			}
		}
	}

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint hWnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hWnd, nint hDC);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleBitmap(nint hdc, int cx, int cy);

	[DllImport("gdi32.dll")]
	private static extern nint SelectObject(nint hdc, nint h);

	[DllImport("gdi32.dll")]
	private static extern bool BitBlt(nint hdcDest, int xDest, int yDest, int width, int height, nint hdcSrc, int xSrc, int ySrc, uint rop);

	[DllImport("gdi32.dll")]
	private static extern int GetDIBits(nint hdc, nint hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, nint lpbi, uint uUsage);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint hObject);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteDC(nint hdc);
}
