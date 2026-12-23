using System.IO;
using RemnantPriceCheck.Capture;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace RemnantPriceCheck.Ocr;

public sealed class OcrService
{
    private readonly OcrEngine _engine;
    public string ActiveLanguageTag => _engine.RecognizerLanguage.LanguageTag;

    public static IReadOnlyList<string> GetInstalledLanguageTags() =>
        OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToList();

    public static bool IsLanguageAvailable(string tag) =>
        OcrEngine.TryCreateFromLanguage(new Language(tag)) is not null;

    public OcrService(string languageTag)
    {
        _engine = OcrEngine.TryCreateFromLanguage(new Language(languageTag))
            ?? OcrEngine.TryCreateFromUserProfileLanguages()
            ?? OcrEngine.TryCreateFromLanguage(new Language("en-US"))
            ?? throw new InvalidOperationException("Windows OCR недоступен: установите языковой пакет распознавания текста в Windows.");
    }

    public async Task<IReadOnlyList<OcrLineBox>> RecognizeAsync(BgraImage image, double scale, int offsetX, CancellationToken ct = default)
    {
        byte[] bmpBytes = ImageProcessor.ToBmpFileBytes(image);
        using var ms = new MemoryStream(bmpBytes, writable: false);
        using var stream = ms.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(ct);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(ct);

        var result = await _engine.RecognizeAsync(softwareBitmap).AsTask(ct);

        var lines = new List<OcrLineBox>();
        foreach (var line in result.Lines)
        {
            if (line.Words.Count == 0 || string.IsNullOrWhiteSpace(line.Text)) continue;
            double l = double.MaxValue, t = double.MaxValue, r = double.MinValue, b = double.MinValue;
            foreach (var w in line.Words)
            {
                var box = w.BoundingRect;
                if (box.X < l) l = box.X;
                if (box.Y < t) t = box.Y;
                if (box.X + box.Width > r) r = box.X + box.Width;
                if (box.Y + box.Height > b) b = box.Y + box.Height;
            }
            lines.Add(new OcrLineBox(
                line.Text.Trim(),
                l / scale + offsetX,
                t / scale,
                r / scale + offsetX,
                b / scale));
        }
        return lines;
    }

    // Crops icon column, inverts light-on-dark text, upscales within OCR engine limits, runs OCR,
    // and returns line boxes mapped back to the original region coordinates.
    public async Task<(IReadOnlyList<OcrLineBox> Lines, BgraImage PreparedImage)> ScanRegionAsync(
        BgraImage region, double leftCropFraction, double rightTrimFraction, bool invert, CancellationToken ct = default)
    {
        int leftCut = (int)Math.Round(region.Width * leftCropFraction);
        int rightCut = (int)Math.Round(region.Width * rightTrimFraction);
        int cropW = Math.Max(1, region.Width - leftCut - rightCut);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        var cropped = ImageProcessor.Crop(region, leftCut, 0, cropW, region.Height);
        if (invert) ImageProcessor.Invert(cropped);

        double maxDim = OcrEngine.MaxImageDimension > 0 ? OcrEngine.MaxImageDimension : 2600;
        double desiredScale = 3.0;
        double maxAllowedScale = maxDim / Math.Max(cropped.Width, cropped.Height);
        double scale = Math.Min(desiredScale, maxAllowedScale);

        var prepared = scale != 1.0 ? ImageProcessor.Scale(cropped, scale) : cropped;
        var lines = await RecognizeAsync(prepared, scale, leftCut, cts.Token).ConfigureAwait(false);
        return (lines, prepared);
    }
}
