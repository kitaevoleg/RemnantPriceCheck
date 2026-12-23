using System.Text;
using System.Text.RegularExpressions;

namespace RemnantPriceCheck.Pricing;

public static class NameNormalizer
{
    private static readonly Regex NonWordSpace = new(@"[^\w\s]", RegexOptions.Compiled);
    private static readonly Regex MultiSpace = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex MultSign = new(@"(?<=\d)\s*×|×(?=\s*\d)", RegexOptions.Compiled);

    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var s = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        s = MultSign.Replace(s, "x");
        s = NonWordSpace.Replace(s, " ");
        s = MultiSpace.Replace(s, " ");
        return s.Trim();
    }

    public static string DigitFold(string normalized)
    {
        if (!normalized.Contains("level", StringComparison.Ordinal))
        {
            var sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
                sb.Append(c switch
                {
                    '0' => 'o',
                    '1' => 'l',
                    '5' => 's',
                    '8' => 'b',
                    _ => c,
                });
            return sb.ToString();
        }
        return normalized;
    }

    public static string? ExtractLevel(string normalized)
    {
        var m = Regex.Match(normalized, @"\blevel\s+(\d{1,2})\b");
        if (m.Success) return m.Groups[1].Value.TrimStart('0') is { Length: > 0 } n ? n : "0";
        return null;
    }
}
