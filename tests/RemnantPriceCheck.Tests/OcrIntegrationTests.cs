using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RemnantPriceCheck.Capture;
using RemnantPriceCheck.Ocr;
using RemnantPriceCheck.Pricing;

namespace RemnantPriceCheck.Tests;

public class OcrIntegrationTests
{
    [Fact]
    public void WinRtOcr_ReadsSyntheticRemnantPanel_AndMatchesPrices()
    {
        List<string> errors = new();
        List<(string Raw, string Norm, int Qty)> parsedSnapshot = new();
        int installedCount = 0;
        string activeTag = "";
        double brightness = 0;

        var thread = new Thread(() =>
        {
            try
            {
                installedCount = OcrService.GetInstalledLanguageTags().Count;
                const int W = 640, H = 640;
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x22, 0x1C, 0x17)), null, new Rect(0, 0, W, H));
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x2E, 0x25, 0x1D)), null, new Rect(18, 50, 600, 540));

                    string[] labels =
                    [
                        "3x Chaos Orb",
                        "1x Divine Orb",
                        "12x Orb of Alchemy",
                        "2x Uncut Skill Gem (Level 15)",
                        "4x Thaumaturgic Flux (Level 17)",
                        "1x Expedition Logbook",
                    ];

                    var brush = new SolidColorBrush(Color.FromRgb(0xE8, 0xD5, 0xB0));
                    var typeface = new Typeface("Georgia");
                    for (int i = 0; i < labels.Length; i++)
                    {
                        double y = 72 + i * 82;
                        var iconBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x7A, 0xE0));
                        for (int k = 0; k < 3; k++)
                            dc.DrawRoundedRectangle(iconBrush, null, new Rect(30 + k * 46, y - 16, 38, 38), 3, 3);

                        var ft = new FormattedText(labels[i], System.Globalization.CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight, typeface, 26, brush, 1.0);
                        dc.DrawText(ft, new Point(205, y - 12));
                    }
                }

                var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(visual);
                int stride = W * 4;
                var pixels = new byte[stride * H];
                rtb.CopyPixels(pixels, stride, 0);
                for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
                var bgra = new BgraImage(W, H, pixels);

                brightness = ImageProcessor.MeanBrightness(bgra);
                var ocr = new OcrService("en-US");
                activeTag = ocr.ActiveLanguageTag;

                var (lines, _) = ocr.ScanRegionAsync(bgra, 0.30, 0.02, true).GetAwaiter().GetResult();
                foreach (var l in lines)
                {
                    var p = RowParser.ParseLine(l);
                    if (p is not null) parsedSnapshot.Add((p.RawText, p.NormalizedName, p.Multiplier));
                }
            }
            catch (Exception ex) { errors.Add(ex.ToString()); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "OCR integration test timed out");
        Assert.True(errors.Count == 0, errors.FirstOrDefault());

        Assert.True(installedCount > 0);
        Assert.True(brightness < 100, $"Expected dark panel background, got {brightness:F1}");
        Assert.Contains(parsedSnapshot, r => r.Norm == "chaos orb" && r.Qty == 3);
        Assert.Contains(parsedSnapshot, r => r.Norm == "divine orb");
        Assert.Contains(parsedSnapshot, r => r.Norm == "orb of alchemy" && r.Qty == 12);
        Assert.Contains(parsedSnapshot, r => r.Norm == "uncut skill gem level 15" && r.Qty == 2);
        Assert.Contains(parsedSnapshot, r => r.Norm == "thaumaturgic flux level 17" && r.Qty == 4);
        Assert.Contains(parsedSnapshot, r => r.Norm == "expedition logbook");
    }

    [Fact]
    public async Task LivePoeNinja_FetchReturnsRealPrices()
    {
        using var service = new PriceService();
        bool ok = await service.FetchNowAsync("Conquerors of Wraeclast");
        Assert.True(ok, "Fetch from poe.ninja failed");
        Assert.True(service.ItemCount > 300, $"Expected >300 priced items, got {service.ItemCount}");

        var matcher = new PriceMatcher(service.Prices);
        var (div, exact) = matcher.Resolve("divine orb");
        Assert.NotNull(div);
        Assert.True(div!.Exalted > 50m);
        Assert.Equal(1m, div.Divine, 3);

        var (gem, _) = matcher.Resolve("uncut skill gem level 15");
        Assert.NotNull(gem);
        Assert.True(gem!.Exalted > 0);
    }
}
