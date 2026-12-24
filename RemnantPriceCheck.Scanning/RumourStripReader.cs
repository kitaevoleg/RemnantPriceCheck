using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RemnantPriceCheck.Capture;
using RemnantPriceCheck.Ocr;

namespace RemnantPriceCheck.Scanning;

internal static class RumourStripReader
{
    // Geometry is relative to the distance between the centres of the two labels.
    private static readonly double[] Centres = [.25,.51,.77];

    internal static async Task<RumourPanel?> Read(OcrService ocr, BgraImage inverted,
        IReadOnlyList<OcrLineBox> lines, CancellationToken token)
    {
        if (Rumours.Locate(lines) is not { } anchors) return null;
        var (header,footer) = anchors;
        double span = footer.CenterY-header.CenterY;
        double cx = (header.Left+header.Right+footer.Left+footer.Right)/4;
        int x = (int)Math.Round(cx-.86*span);
        int width = (int)Math.Round(1.72*span), height = (int)Math.Round(.216*span);
        if (height<14 || x<0 || x+width>inverted.Width) return null;

        var rows = new List<Rumour>();
        bool gap = false, verified = true;
        foreach (double centre in Centres)
        {
            double cy = header.CenterY + centre*span;
            int y = (int)Math.Round(cy-height/2.0);
            if (y<0 || y+height>inverted.Height) return null;
            var pieces = lines.Where(l=>Math.Abs(l.CenterY-cy)<.12*span &&
                Math.Abs((l.Left+l.Right)/2-cx)<width*.5).OrderBy(l=>l.Left);
            string originalText = string.Join(" ",pieces.Select(l=>l.Text));
            var original = Rumours.Resolve(originalText);
            var strip = ImageProcessor.Crop(inverted,x,y,width,height);
            if (!CleanPaper(strip))
            {
                if (original.Name.Length>0) return null;
                gap = true;
                continue;
            }
            if (gap) verified = false;
            var scan = await ocr.ScanRegionAsync(strip,0,0,false,token);
            string text = string.Join(" ",scan.Lines.OrderBy(l=>l.Left).Select(l=>l.Text));
            var readings = new List<string> { originalText, text };
            var isolated = Combine(readings);
            if (isolated.Rating=="?")
            {
                var raw = ImageProcessor.Crop(inverted,x,y,width,height);
                ImageProcessor.Invert(raw);
                double limit = (double)Windows.Media.Ocr.OcrEngine.MaxImageDimension/width;
                foreach (double scale in new[]{Math.Min(2,limit),Math.Min(3,limit)}.Distinct())
                {
                    var retry = await ocr.RecognizeAsync(ImageProcessor.Scale(raw,scale),scale,0,token);
                    readings.Add(string.Join(" ",retry.OrderBy(l=>l.Left).Select(l=>l.Text)));
                    isolated = Combine(readings);
                    if (isolated.Rating!="?") break;
                }
            }
            rows.Add(isolated.Name.Length==0 ? new("Строка не прочитана","","","?") : isolated);
        }
        if (rows.Count==0) return null;
        return new(header.Left,header.Right,header.Top,rows.ToArray(),LayoutVerified:verified);
    }

    internal static Rumour Combine(IEnumerable<string> readings)
    {
        var texts = readings.Where(s=>!string.IsNullOrWhiteSpace(s)).ToArray();
        var votes = new List<Rumour>();
        var strong = new HashSet<Rumour>();
        foreach (var text in texts)
        {
            var match = Rumours.Resolve(text);
            if (match.Rating!="?") { strong.Add(match); votes.Add(match); }
            else if (Rumours.RankHandwriting(text) is { } guess) votes.Add(guess);
        }
        var groups = votes.GroupBy(v=>v).OrderByDescending(g=>g.Count()).ToArray();
        if (groups.Length>0)
        {
            var first = groups[0];
            if (first.Count()>=2 && (groups.Length==1 || first.Count()>groups[1].Count()) &&
                (strong.Count==0 || strong.Contains(first.Key))) return first.Key;
            if (strong.Count==1 && groups.Length==1) return first.Key;
        }
        return new(texts.FirstOrDefault() ?? "","","","?");
    }

    private static bool CleanPaper(BgraImage strip)
    {
        // Estimate the parchment tone independently for each row and suppress its texture.
        var pixels = strip.Pixels;
        var histogram = new int[256];
        for (int i=1;i<pixels.Length;i+=4) histogram[pixels[i]]++;
        int median=0, remaining=strip.Width*strip.Height/2;
        while (median<255 && (remaining-=histogram[median])>0) median++;
        if (median>120) return false;
        int ink=0;
        for (int i=0;i<pixels.Length;i+=4)
        {
            int contrast = pixels[i+1]-median;
            if (contrast>65) ink++;
            byte value = (byte)Math.Clamp(255-(contrast-32)*3,0,255);
            pixels[i]=pixels[i+1]=pixels[i+2]=value;
            pixels[i+3]=255;
        }
        return ink>strip.Width*strip.Height*.006;
    }
}
