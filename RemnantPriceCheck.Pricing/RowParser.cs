using System;
using System.Text.RegularExpressions;

namespace RemnantPriceCheck.Pricing;

public static class RowParser
{
	private static readonly Regex TrailingStackBrackets = new Regex("\\s*[(\\[{（【〔]\\s*(\\d{1,3}|[lLoOsS]{1,2})\\s*[)\\]}）】〕]\\s*$", RegexOptions.Compiled);

	private static readonly Regex TrailingBareX = new Regex("\\s+[xх×]\\s*([\\dloisOBзЗ]{1,3})\\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex LeadingMult = new Regex("(?<![a-z0-9])(\\d{1,3}|[li1][o0]\\d?|[li]\\d{0,2}|\\d{1,2}[li])\\s*[xх](?![0-9])", RegexOptions.Compiled);

	private static readonly Regex AnyMult = new Regex("(?<![a-z0-9])(\\d{1,3})\\s*[xх](?![0-9])", RegexOptions.Compiled);

	public static ParsedRow? ParseLine(OcrLineBox line, bool useBracketCountAsQuantity = false)
	{
		if (string.IsNullOrWhiteSpace(line.Text))
		{
			return null;
		}
		string text = line.Text.Trim();
		int num = 0;
		Match match = TrailingStackBrackets.Match(text);
		if (match.Success && TryOcrInt(match.Groups[1].Value, out var value) && value >= 1)
		{
			num = value;
			text = text.Substring(0, match.Index).TrimEnd();
		}
		string text2 = NameNormalizer.Normalize(text);
		string text3 = text2;
		int multiplier = 1;
		bool multiplierExplicit = false;
		Match match2 = LeadingMult.Match(text2);
		if (match2.Success && TryOcrInt(match2.Groups[1].Value, out var value2) && value2 >= 1)
		{
			multiplier = Math.Min(value2, 999);
			multiplierExplicit = true;
			text3 = text2.Substring(match2.Index + match2.Length);
		}
		else
		{
			Match match3 = AnyMult.Match(text2);
			if (match3.Success && text2.Length - (match3.Index + match3.Length) >= 5 && int.TryParse(match3.Groups[1].Value, out var result) && result >= 1)
			{
				multiplier = Math.Min(result, 999);
				multiplierExplicit = true;
				text3 = text2.Substring(match3.Index + match3.Length);
			}
			else
			{
				Match match4 = TrailingBareX.Match(text);
				if (match4.Success && TryOcrInt(match4.Groups[1].Value, out var value3) && value3 >= 1)
				{
					multiplier = Math.Min(value3, 999);
					multiplierExplicit = true;
					text3 = NameNormalizer.Normalize(text.Substring(0, match4.Index));
				}
				else if (((num > 0) & useBracketCountAsQuantity) && !IsGemLevel(text3))
				{
					multiplier = num;
					multiplierExplicit = true;
				}
			}
		}
		text3 = StripLeadingNoise(text3);
		if (num > 0 && IsGemLevel(text3))
		{
			text3 = $"{text3} level {num}".Trim();
		}
		if (RejectReason(text3, multiplierExplicit) != null)
		{
			return null;
		}
		int centerY = (int)Math.Round(line.CenterY);
		return new ParsedRow(text3, line.Text.Trim(), centerY, multiplier, multiplierExplicit, num);
	}

	private static bool IsGemLevel(string name)
	{
		if (name.Split(' ').Contains("gem"))
		{
			return !name.Contains("level", StringComparison.Ordinal);
		}
		return false;
	}

	internal static string StripLeadingNoise(string normalized)
	{
		string text = normalized.TrimStart();
		string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		int i;
		for (i = 0; i < array.Length - 1 && array[i].Length <= 2; i++)
		{
		}
		if (i > 0)
		{
			text = string.Join(' ', array[i..]);
		}
		text = Regex.Replace(text, "^[^\\p{L}]+", "");
		return text.Trim();
	}

	public static string? RejectReason(string normalized, bool multiplierExplicit = false)
	{
		if (normalized.Length < 4)
		{
			return "short";
		}
		int num = (multiplierExplicit ? 3 : 4);
		int num2 = 0;
		bool flag = false;
		for (int i = 0; i < normalized.Length; i++)
		{
			if (char.IsLetter(normalized[i]))
			{
				num2++;
				if (num2 >= num)
				{
					flag = true;
				}
			}
			else
			{
				num2 = 0;
			}
		}
		if (!flag)
		{
			return "noword";
		}
		return null;
	}

	private static bool TryOcrInt(string token, out int value)
	{
		return int.TryParse(token.Replace('l', '1').Replace('L', '1').Replace('i', '1')
			.Replace('I', '1')
			.Replace('o', '0')
			.Replace('O', '0')
			.Replace('s', '5')
			.Replace('S', '5')
			.Replace('B', '8')
			.Replace('з', '3')
			.Replace('З', '3'), out value);
	}
}

