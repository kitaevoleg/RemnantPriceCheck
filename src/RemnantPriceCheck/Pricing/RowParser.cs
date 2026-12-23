using System.Text.RegularExpressions;

namespace RemnantPriceCheck.Pricing;

public static class RowParser
{
    // Bracketed count at the very end: "(3)", "[14]" — never "(Level 19)" (too long + space inside).
    private static readonly Regex TrailingStackBrackets = new(
        @"\s*[(\[{（【〔]\s*(\d{1,3}|[lLoOsS]{1,2})\s*[)\]}）】〕]\s*$", RegexOptions.Compiled);

    private static readonly Regex TrailingBareX = new(
        @"\s+[xх×]\s*([\dloisOBзЗ]{1,3})\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex LeadingMult = new(
        @"(?<![a-z0-9])(\d{1,3}|[lI]\d{0,2}|\d{1,2}[lI])\s*[xх](?![0-9])", RegexOptions.Compiled);

    private static readonly Regex AnyMult = new(
        @"(?<![a-z0-9])(\d{1,3})\s*[xх](?![0-9])", RegexOptions.Compiled);

    public static ParsedRow? ParseLine(OcrLineBox line, bool useBracketCountAsQuantity = false)
    {
        if (string.IsNullOrWhiteSpace(line.Text)) return null;

        string raw = line.Text.Trim();
        int bracketCount = 0;

        var bm = TrailingStackBrackets.Match(raw);
        if (bm.Success && TryOcrInt(bm.Groups[1].Value, out int bval) && bval >= 1)
        {
            bracketCount = bval;
            raw = raw[..bm.Index].TrimEnd();
        }
        else
        {
            // Remove the bracket group from raw only if it is NOT a "(Level N)" suffix.
            var lm = TrailingBareX.Match(raw);
            if (lm.Success && TryOcrInt(lm.Groups[1].Value, out int tval) && tval >= 1)
            {
                // Handled below via normalized string, keep raw intact for context.
            }
        }

        var fullNorm = NameNormalizer.Normalize(raw);
        string namePart = fullNorm;
        int multiplier = 1;
        bool multiplierExplicit = false;

        var lead = LeadingMult.Match(fullNorm);
        if (lead.Success && TryOcrInt(lead.Groups[1].Value, out int lmVal) && lmVal >= 1)
        {
            multiplier = Math.Min(lmVal, 999);
            multiplierExplicit = true;
            namePart = fullNorm[(lead.Index + lead.Length)..];
        }
        else
        {
            // Leading icon noise may contain a fake "x" or digits; try AnyMult if it leaves a real name.
            var any = AnyMult.Match(fullNorm);
            if (any.Success && fullNorm.Length - (any.Index + any.Length) >= 5 &&
                int.TryParse(any.Groups[1].Value, out int amVal) && amVal >= 1)
            {
                multiplier = Math.Min(amVal, 999);
                multiplierExplicit = true;
                namePart = fullNorm[(any.Index + any.Length)..];
            }
            else
            {
                var trail = TrailingBareX.Match(raw);
                if (trail.Success && TryOcrInt(trail.Groups[1].Value, out int tv) && tv >= 1)
                {
                    multiplier = Math.Min(tv, 999);
                    multiplierExplicit = true;
                    namePart = fullNorm[..trail.Index];
                }
                else if (bracketCount > 0 && useBracketCountAsQuantity)
                {
                    multiplier = bracketCount;
                    multiplierExplicit = true;
                }
            }
        }

        namePart = StripLeadingNoise(namePart);

        // OCR dropped the word "Level" inside brackets ("Uncut Skill Gem (15)"): restore level for gem matching.
        if (bracketCount > 0 && namePart.Contains("gem", StringComparison.Ordinal) &&
            !namePart.Contains("level", StringComparison.Ordinal))
        {
            namePart = $"{namePart} level {bracketCount}".Trim();
        }

        if (RejectReason(namePart, multiplierExplicit) is not null) return null;

        int centerY = (int)Math.Round(line.CenterY);
        return new ParsedRow(namePart, line.Text.Trim(), centerY, multiplier, multiplierExplicit, bracketCount);
    }

    internal static string StripLeadingNoise(string normalized)
    {
        string s = normalized.TrimStart();
        var tokens = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int idx = 0;
        while (idx < tokens.Length - 1 && tokens[idx].Length <= 2)
            idx++;
        if (idx > 0) s = string.Join(' ', tokens[idx..]);
        s = Regex.Replace(s, @"^[^\p{L}]+", "");
        return s.Trim();
    }

    public static string? RejectReason(string normalized, bool multiplierExplicit = false)
    {
        if (normalized.Length < 4) return "short";
        int minWord = multiplierExplicit ? 3 : 4;
        int run = 0;
        bool hasLongWord = false;
        foreach (char c in normalized)
        {
            if (char.IsLetter(c))
            {
                run++;
                if (run >= minWord) hasLongWord = true;
            }
            else run = 0;
        }
        return hasLongWord ? null : "noword";
    }

    private static bool TryOcrInt(string token, out int value)
    {
        string digits = token
            .Replace('l', '1').Replace('L', '1')
            .Replace('i', '1').Replace('I', '1')
            .Replace('o', '0').Replace('O', '0')
            .Replace('s', '5').Replace('S', '5')
            .Replace('B', '8')
            .Replace('з', '3').Replace('З', '3');
        return int.TryParse(digits, out value);
    }
}
