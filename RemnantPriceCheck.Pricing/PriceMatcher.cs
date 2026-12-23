using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RemnantPriceCheck.Pricing;

public sealed class PriceMatcher
{
	private readonly IReadOnlyDictionary<string, PriceEntry> _prices;

	private readonly IReadOnlyDictionary<int, List<string>> _keysByLength;

	private readonly Dictionary<string, (PriceEntry? Entry, bool Exact)> _cache = new Dictionary<string, (PriceEntry, bool)>();

	public PriceMatcher(IReadOnlyDictionary<string, PriceEntry> prices)
	{
		_prices = prices;
		_keysByLength = (from k in prices.Keys
			group k by k.Length).ToDictionary((IGrouping<int, string> g) => g.Key, (IGrouping<int, string> g) => g.ToList());
	}

	public (PriceEntry? Entry, bool Exact) Resolve(string normalizedName)
	{
		if (string.IsNullOrWhiteSpace(normalizedName))
		{
			return (Entry: null, Exact: false);
		}
		if (_cache.TryGetValue(normalizedName, out (PriceEntry, bool) value))
		{
			return value;
		}
		(PriceEntry, bool) tuple = ResolveUncached(normalizedName);
		_cache[normalizedName] = tuple;
		return tuple;
	}

	private (PriceEntry? Entry, bool Exact) ResolveUncached(string name)
	{
		if (_prices.TryGetValue(name, out PriceEntry value))
		{
			return (Entry: value, Exact: true);
		}
		string text = NameNormalizer.ExtractLevel(name);
		if (text == null)
		{
			if (name.Contains("gem", StringComparison.Ordinal))
			{
				Match match = Regex.Match(name, "^(uncut\\s+\\w+\\s+gem)\\s+(\\d{1,2})$");
				if (match.Success && int.TryParse(match.Groups[2].Value, out var result) && result >= 1 && result <= 20)
				{
					string key = $"{match.Groups[1].Value} level {result}";
					if (_prices.TryGetValue(key, out PriceEntry value2))
					{
						return (Entry: value2, Exact: true);
					}
				}
			}
			string text2 = NameNormalizer.DigitFold(name);
			if (text2 != name && _prices.TryGetValue(text2, out PriceEntry value3))
			{
				return (Entry: value3, Exact: false);
			}
		}
		int length = name.Length;
		int num = ((length >= 5) ? ((length < 9) ? 1 : ((length < 15) ? 2 : 3)) : 0);
		if (num == 0)
		{
			return (Entry: null, Exact: false);
		}
		int num2 = int.MaxValue;
		string text3 = null;
		bool flag = false;
		int num3 = Math.Max(1, length - num);
		int num4 = length + num;
		for (int i = num3; i <= num4; i++)
		{
			if (!_keysByLength.TryGetValue(i, out List<string> value4))
			{
				continue;
			}
			foreach (string item in value4)
			{
				if ((text != null && NameNormalizer.ExtractLevel(item) != text) || (text == null && NameNormalizer.ExtractLevel(item) != null))
				{
					continue;
				}
				int num5 = DamerauLevenshtein.Bounded(name, item, num);
				if (num5 >= 0 && num5 <= num)
				{
					if (num5 < num2)
					{
						num2 = num5;
						text3 = item;
						flag = false;
					}
					else if (num5 == num2 && text3 != item)
					{
						flag = true;
					}
				}
			}
		}
		if (text3 != null && !flag && _prices.TryGetValue(text3, out PriceEntry value5))
		{
			return (Entry: value5, Exact: false);
		}
		return (Entry: null, Exact: false);
	}
}
