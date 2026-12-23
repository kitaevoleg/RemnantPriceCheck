using System.Runtime.InteropServices;

namespace RemnantPriceCheck.Capture;

public sealed record BgraImage(int Width, int Height, byte[] Pixels)
{
    public int Stride => Width * 4;
}

public static class ScreenCapture
{
    private const uint SRCCOPY = 0x00CC0020;
    private const uint CAPTUREBLT = 0x40000000;
    private const uint DIB_RGB_COLORS = 0;

    public static BgraImage Capture(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));

        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = IntPtr.Zero;
        IntPtr bmp = IntPtr.Zero;
        IntPtr oldObj = IntPtr.Zero;
        try
        {
            memDc = CreateCompatibleDC(screenDc);
            bmp = CreateCompatibleBitmap(screenDc, width, height);
            oldObj = SelectObject(memDc, bmp);

            if (!BitBlt(memDc, 0, 0, width, height, screenDc, x, y, SRCCOPY | CAPTUREBLT))
                throw new InvalidOperationException("BitBlt failed.");

            var pixels = new byte[width * height * 4];
            IntPtr bmi = Marshal.AllocHGlobal(40 + 256);
            try
            {
                for (int i = 0; i < 40 + 256; i++) Marshal.WriteByte(bmi, i, 0);
                Marshal.WriteInt32(bmi, 0, 40);
                Marshal.WriteInt32(bmi, 4, width);
                Marshal.WriteInt32(bmi, 8, -height); // top-down
                Marshal.WriteInt16(bmi, 12, 1);
                Marshal.WriteInt16(bmi, 14, 32);
                Marshal.WriteInt32(bmi, 16, 0);
                int lines = GetDIBits(memDc, bmp, 0, (uint)height, pixels, bmi, DIB_RGB_COLORS);
                if (lines == 0) throw new InvalidOperationException("GetDIBits failed.");
            }
            finally { Marshal.FreeHGlobal(bmi); }

            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            return new BgraImage(width, height, pixels);
        }
        finally
        {
            if (oldObj != IntPtr.Zero) SelectObject(memDc, oldObj);
            if (bmp != IntPtr.Zero) DeleteObject(bmp);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int width, int height, IntPtr hdcSrc, int xSrc, int ySrc, uint rop);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, IntPtr lpbi, uint uUsage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
}
