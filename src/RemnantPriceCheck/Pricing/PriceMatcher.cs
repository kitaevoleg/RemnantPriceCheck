namespace RemnantPriceCheck.Pricing;

public sealed class PriceMatcher
{
    private readonly IReadOnlyDictionary<string, PriceEntry> _prices;
    private readonly IReadOnlyDictionary<int, List<string>> _keysByLength;
    private readonly Dictionary<string, (PriceEntry? Entry, bool Exact)> _cache = new();

    public PriceMatcher(IReadOnlyDictionary<string, PriceEntry> prices)
    {
        _prices = prices;
        _keysByLength = prices.Keys
            .GroupBy(k => k.Length)
            .ToDictionary(g => g.Key, g => g.ToList());
    }

    public (PriceEntry? Entry, bool Exact) Resolve(string normalizedName)
    {
        if (string.IsNullOrWhiteSpace(normalizedName)) return (null, false);
        if (_cache.TryGetValue(normalizedName, out var cached)) return cached;

        var result = ResolveUncached(normalizedName);
        _cache[normalizedName] = result;
        return result;
    }

    private (PriceEntry? Entry, bool Exact) ResolveUncached(string name)
    {
        if (_prices.TryGetValue(name, out var exact)) return (exact, true);

        string? level = NameNormalizer.ExtractLevel(name);
        if (level is null)
        {
            // Unparenthesized gem level: "uncut skill gem 15"
            if (name.Contains("gem", StringComparison.Ordinal))
            {
                var m = System.Text.RegularExpressions.Regex.Match(name, @"^(uncut\s+\w+\s+gem)\s+(\d{1,2})$");
                if (m.Success && int.TryParse(m.Groups[2].Value, out int lv) && lv is >= 1 and <= 20)
                {
                    var rebuilt = $"{m.Groups[1].Value} level {lv}";
                    if (_prices.TryGetValue(rebuilt, out var gemEntry)) return (gemEntry, true);
                }
            }

            var folded = NameNormalizer.DigitFold(name);
            if (folded != name && _prices.TryGetValue(folded, out var foldHit)) return (foldHit, false);
        }

        int len = name.Length;
        int maxEdits = len < 5 ? 0 : len < 9 ? 1 : len < 15 ? 2 : 3;
        if (maxEdits == 0) return (null, false);

        int bestDist = int.MaxValue;
        string? bestKey = null;
        bool tie = false;

        int minLen = Math.Max(1, len - maxEdits);
        int maxLen = len + maxEdits;
        for (int l = minLen; l <= maxLen; l++)
        {
            if (!_keysByLength.TryGetValue(l, out var keys)) continue;
            foreach (var key in keys)
            {
                if (level is not null && NameNormalizer.ExtractLevel(key) != level) continue;
                if (level is null && NameNormalizer.ExtractLevel(key) is not null) continue;

                int d = DamerauLevenshtein.Bounded(name, key, maxEdits);
                if (d < 0 || d > maxEdits) continue;

                if (d < bestDist)
                {
                    bestDist = d;
                    bestKey = key;
                    tie = false;
                }
                else if (d == bestDist && bestKey != key)
                {
                    tie = true;
                }
            }
        }

        if (bestKey is not null && !tie && _prices.TryGetValue(bestKey, out var fuzzy))
            return (fuzzy, false);

        return (null, false);
    }
}

public static class DamerauLevenshtein
{
    public static int Bounded(string a, string b, int maxEdits)
    {
        int lenDiff = Math.Abs(a.Length - b.Length);
        if (lenDiff > maxEdits) return -1;

        int n = a.Length, m = b.Length;
        var prevPrev = new int[m + 1];
        var prev = new int[m + 1];
        var curr = new int[m + 1];

        for (int j = 0; j <= m; j++) prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            int rowMin = curr[0];
            for (int j = 1; j <= m; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int val = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    val = Math.Min(val, prevPrev[j - 2] + 1);
                curr[j] = val;
                if (val < rowMin) rowMin = val;
            }
            if (rowMin > maxEdits) return -1;

            (prevPrev, prev, curr) = (prev, curr, prevPrev);
        }

        return prev[m] <= maxEdits ? prev[m] : -1;
    }
}
