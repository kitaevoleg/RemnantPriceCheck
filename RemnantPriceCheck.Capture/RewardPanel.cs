using System;
using System.Collections.Generic;

namespace RemnantPriceCheck.Capture;

public static class RewardPanel
{
    // Sample the parchment across the row, not just behind the OCR text.
    public static List<(int Top, int Bottom)> Rows(BgraImage frame)
    {
        var rows = new List<(int Top, int Bottom)>();
        int width = frame.Width, step = Math.Max(1, width / 160);
        int start = -1, last = -1;
        for (int y = 0; y <= frame.Height; y++)
        {
            int paper = 0, samples = 0;
            if (y < frame.Height)
            {
                for (int x = width / 10; x < width * 9 / 10; x += step)
                {
                    int i = y * frame.Stride + x * 4;
                    int b = frame.Pixels[i], g = frame.Pixels[i+1], r = frame.Pixels[i+2];
                    if (g >= 124 && r >= g && r-g <= 36 && g >= b &&
                        r-b is >= 9 and <= 72) paper++;
                    samples++;
                }
            }
            if (samples > 0 && paper >= samples * .51)
            {
                if (start < 0) start = y;
                last = y;
            }
            else if (start >= 0 && (y == frame.Height || y-last > Math.Max(2,width/160)))
            {
                int height = last-start+1;
                if (height >= Math.Max(7,width/32) && height <= width*.34)
                    rows.Add((start,last));
                start = -1;
            }
        }
        // Require adjacent rows with a narrow separator, allowing wrapped names.
        var connected = new List<(int Top, int Bottom)>();
        for (int i=1; i<rows.Count; i++)
        {
            var a=rows[i-1];
            var b=rows[i];
            int gap=b.Top-a.Bottom-1;
            if (gap > Math.Min(width*.05, Math.Min(a.Bottom-a.Top,b.Bottom-b.Top)*.55)) continue;
            if (connected.Count==0 || connected[^1]!=a) connected.Add(a);
            connected.Add(b);
        }
        if (connected.Count == 0)
        {
            // A single wrapped reward has rune tiles above a right-aligned quantity.
            foreach (var row in rows)
            {
                int h = row.Bottom - row.Top + 1;
                if (h < width * .075 || h > width * .24) continue;
                int strokes = 0;
                for (int y = row.Top + h/10; y < row.Top + h/2; y += 2)
                {
                    bool dark = false;
                    for (int x = width/8; x < width/2; x += step)
                    {
                        bool next = frame.Pixels[y*frame.Stride+x*4+1] < 105;
                        if (next && !dark) strokes++;
                        dark = next;
                    }
                }
                if (strokes >= h/4) connected.Add(row);
            }
        }
        return connected;
    }
}



