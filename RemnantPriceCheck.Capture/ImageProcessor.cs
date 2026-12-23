using System;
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
		byte[] array = new byte[w * h * 4];
		for (int i = 0; i < h; i++)
		{
			Buffer.BlockCopy(src.Pixels, ((y + i) * src.Width + x) * 4, array, i * w * 4, w * 4);
		}
		return new BgraImage(w, h, array);
	}

	public static void Invert(BgraImage img)
	{
		byte[] pixels = img.Pixels;
		for (int i = 0; i < pixels.Length; i += 4)
		{
			pixels[i] = (byte)(255 - pixels[i]);
			pixels[i + 1] = (byte)(255 - pixels[i + 1]);
			pixels[i + 2] = (byte)(255 - pixels[i + 2]);
			pixels[i + 3] = byte.MaxValue;
		}
	}

	public static BgraImage Scale(BgraImage src, double scale)
	{
		TransformedBitmap transformedBitmap = new TransformedBitmap(BitmapSource.Create(src.Width, src.Height, 96.0, 96.0, PixelFormats.Bgra32, null, src.Pixels, src.Stride), new ScaleTransform(scale, scale));
		int pixelWidth = transformedBitmap.PixelWidth;
		int pixelHeight = transformedBitmap.PixelHeight;
		byte[] pixels = new byte[pixelWidth * pixelHeight * 4];
		transformedBitmap.CopyPixels(pixels, pixelWidth * 4, 0);
		return new BgraImage(pixelWidth, pixelHeight, pixels);
	}

	public static double MeanBrightness(BgraImage img, double startXFraction = 0.35, double endXFraction = 0.98)
	{
		int num = (int)((double)img.Width * startXFraction);
		int num2 = Math.Max(num + 1, (int)((double)img.Width * endXFraction));
		long num3 = 0L;
		long num4 = 0L;
		for (int i = 0; i < img.Height; i += 3)
		{
			int num5 = i * img.Stride;
			for (int j = num; j < num2 && j < img.Width; j += 3)
			{
				int num6 = num5 + j * 4;
				num3 += (img.Pixels[num6 + 2] * 299 + img.Pixels[num6 + 1] * 587 + img.Pixels[num6] * 114) / 1000;
				num4++;
			}
		}
		if (num4 <= 0)
		{
			return 255.0;
		}
		return (double)num3 / (double)num4;
	}

	public static void SavePng(BgraImage img, string path)
	{
		BitmapSource source = BitmapSource.Create(img.Width, img.Height, 96.0, 96.0, PixelFormats.Bgra32, null, img.Pixels, img.Stride);
		PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
		pngBitmapEncoder.Frames.Add(BitmapFrame.Create(source));
		using FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write);
		pngBitmapEncoder.Save(stream);
	}

	public static byte[] ToBmpFileBytes(BgraImage img)
	{
		int num = img.Width * img.Height * 4;
		int num2 = 54 + num;
		byte[] array = new byte[num2];
		array[0] = 66;
		array[1] = 77;
		BitConverter.GetBytes(num2).CopyTo(array, 2);
		BitConverter.GetBytes(54).CopyTo(array, 10);
		BitConverter.GetBytes(40).CopyTo(array, 14);
		BitConverter.GetBytes(img.Width).CopyTo(array, 18);
		BitConverter.GetBytes(img.Height).CopyTo(array, 22);
		BitConverter.GetBytes((short)1).CopyTo(array, 26);
		BitConverter.GetBytes((short)32).CopyTo(array, 28);
		BitConverter.GetBytes(num).CopyTo(array, 34);
		for (int i = 0; i < img.Height; i++)
		{
			int num3 = img.Height - 1 - i;
			Buffer.BlockCopy(img.Pixels, num3 * img.Stride, array, 54 + i * img.Stride, img.Stride);
		}
		return array;
	}
}
