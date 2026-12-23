using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RemnantPriceCheck.Capture;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace RemnantPriceCheck.Ocr;

public sealed class OcrService
{
	private readonly OcrEngine _engine;

	public string ActiveLanguageTag => _engine.RecognizerLanguage.LanguageTag;

	public static IReadOnlyList<string> GetInstalledLanguageTags()
	{
		return OcrEngine.AvailableRecognizerLanguages.Select((Language l) => l.LanguageTag).ToList();
	}

	public static bool IsLanguageAvailable(string tag)
	{
		return (object)OcrEngine.TryCreateFromLanguage(new Language(tag)) != null;
	}

	public OcrService(string languageTag)
	{
		_engine = OcrEngine.TryCreateFromLanguage(new Language(languageTag)) ?? OcrEngine.TryCreateFromUserProfileLanguages() ?? OcrEngine.TryCreateFromLanguage(new Language("en-US")) ?? throw new InvalidOperationException("Windows OCR недоступен: установите языковой пакет распознавания текста в Windows.");
	}

	public async Task<IReadOnlyList<OcrLineBox>> RecognizeAsync(BgraImage image, double scale, int offsetX, CancellationToken ct = default(CancellationToken))
	{
		byte[] buffer = ImageProcessor.ToBmpFileBytes(image);
		using MemoryStream ms = new MemoryStream(buffer, writable: false);
		using IRandomAccessStream stream = ms.AsRandomAccessStream();
		using SoftwareBitmap softwareBitmap = await (await BitmapDecoder.CreateAsync(stream).AsTask(ct)).GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(ct);
		OcrResult ocrResult = await _engine.RecognizeAsync(softwareBitmap).AsTask(ct);
		List<OcrLineBox> list = new List<OcrLineBox>();
		foreach (OcrLine line in ocrResult.Lines)
		{
			if (line.Words.Count == 0 || string.IsNullOrWhiteSpace(line.Text))
			{
				continue;
			}
			double num = double.MaxValue;
			double num2 = double.MaxValue;
			double num3 = double.MinValue;
			double num4 = double.MinValue;
			foreach (OcrWord word in line.Words)
			{
				Rect boundingRect = word.BoundingRect;
				if (boundingRect.X < num)
				{
					num = boundingRect.X;
				}
				if (boundingRect.Y < num2)
				{
					num2 = boundingRect.Y;
				}
				if (boundingRect.X + boundingRect.Width > num3)
				{
					num3 = boundingRect.X + boundingRect.Width;
				}
				if (boundingRect.Y + boundingRect.Height > num4)
				{
					num4 = boundingRect.Y + boundingRect.Height;
				}
			}
			list.Add(new OcrLineBox(line.Text.Trim(), num / scale + (double)offsetX, num2 / scale, num3 / scale + (double)offsetX, num4 / scale));
		}
		return list;
	}

	public async Task<(IReadOnlyList<OcrLineBox> Lines, BgraImage PreparedImage)> ScanRegionAsync(BgraImage region, double leftCropFraction, double rightTrimFraction, bool invert, CancellationToken ct = default(CancellationToken))
	{
		int num = (int)Math.Round((double)region.Width * leftCropFraction);
		int num2 = (int)Math.Round((double)region.Width * rightTrimFraction);
		int w = Math.Max(1, region.Width - num - num2);
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		BgraImage bgraImage = ImageProcessor.Crop(region, num, 0, w, region.Height);
		if (invert)
		{
			ImageProcessor.Invert(bgraImage);
		}
		double num3 = ((OcrEngine.MaxImageDimension != 0) ? OcrEngine.MaxImageDimension : 2600u);
		double val = 3.0;
		double val2 = num3 / (double)Math.Max(bgraImage.Width, bgraImage.Height);
		double num4 = Math.Min(val, val2);
		BgraImage prepared = ((num4 != 1.0) ? ImageProcessor.Scale(bgraImage, num4) : bgraImage);
		return (Lines: await RecognizeAsync(prepared, num4, num, cts.Token).ConfigureAwait(continueOnCapturedContext: false), PreparedImage: prepared);
	}
}
