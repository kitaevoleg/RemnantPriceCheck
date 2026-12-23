using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RemnantPriceCheck.Capture;

public static class ImageProcessor
{
    public static BgraImage Crop(BgraImage src, int x, int y, int w, int h)
    {
        x = Math.Clamp(x, 0, src.Width - 1);
        y = Math.Clamp(y, 0, src.Height - 1);
        w = Math.Clamp(w, 1, src.Width - x);
        h = Math.Clamp(h, 1, src.Height - y);

        var dst = new byte[w * h * 4];
        for (int row = 0; row < h; row++)
            Buffer.BlockCopy(src.Pixels, ((y + row) * src.Width + x) * 4, dst, row * w * 4, w * 4);
        return new BgraImage(w, h, dst);
    }

    public static void Invert(BgraImage img)
    {
        var p = img.Pixels;
        for (int i = 0; i < p.Length; i += 4)
        {
            p[i] = (byte)(255 - p[i]);
            p[i + 1] = (byte)(255 - p[i + 1]);
            p[i + 2] = (byte)(255 - p[i + 2]);
            p[i + 3] = 255;
        }
    }

    public static BgraImage Scale(BgraImage src, double scale)
    {
        var bs = BitmapSource.Create(src.Width, src.Height, 96, 96, PixelFormats.Bgra32, null, src.Pixels, src.Stride);
        var tb = new TransformedBitmap(bs, new ScaleTransform(scale, scale));
        int w = tb.PixelWidth, h = tb.PixelHeight;
        var pixels = new byte[w * h * 4];
        tb.CopyPixels(pixels, w * 4, 0);
        return new BgraImage(w, h, pixels);
    }

    public static double MeanBrightness(BgraImage img, double startXFraction = 0.35, double endXFraction = 0.98)
    {
        int x0 = (int)(img.Width * startXFraction);
        int x1 = Math.Max(x0 + 1, (int)(img.Width * endXFraction));
        long sum = 0;
        long count = 0;
        for (int y = 0; y < img.Height; y += 3)
        {
            int rowStart = y * img.Stride;
            for (int x = x0; x < x1 && x < img.Width; x += 3)
            {
                int i = rowStart + x * 4;
                sum += (img.Pixels[i + 2] * 299 + img.Pixels[i + 1] * 587 + img.Pixels[i] * 114) / 1000;
                count++;
            }
        }
        return count > 0 ? (double)sum / count : 255.0;
    }

    public static void SavePng(BgraImage img, string path)
    {
        var bs = BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Bgra32, null, img.Pixels, img.Stride);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bs));
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        encoder.Save(fs);
    }

    public static byte[] ToBmpFileBytes(BgraImage img)
    {
        int pixelBytes = img.Width * img.Height * 4;
        int fileSize = 54 + pixelBytes;
        var bmp = new byte[fileSize];

        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(fileSize).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(img.Width).CopyTo(bmp, 18);
        BitConverter.GetBytes(img.Height).CopyTo(bmp, 22); // positive = bottom-up rows
        BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((short)32).CopyTo(bmp, 28);
        BitConverter.GetBytes(pixelBytes).CopyTo(bmp, 34);

        for (int row = 0; row < img.Height; row++)
        {
            int srcRow = img.Height - 1 - row;
            Buffer.BlockCopy(img.Pixels, srcRow * img.Stride, bmp, 54 + row * img.Stride, img.Stride);
        }
        return bmp;
    }
}
