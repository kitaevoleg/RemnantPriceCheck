using System;
using System.Text;
using System.Text.RegularExpressions;

namespace RemnantPriceCheck.Pricing;

public static class NameNormalizer
{
	private static readonly Regex NonWordSpace = new Regex("[^\\w\\s]", RegexOptions.Compiled);

	private static readonly Regex MultiSpace = new Regex("\\s+", RegexOptions.Compiled);

	private static readonly Regex MultSign = new Regex("(?<=\\d)\\s*×|×(?=\\s*\\d)", RegexOptions.Compiled);

	public static string Normalize(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return "";
		}
		string input = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
		input = MultSign.Replace(input, "x");
		input = NonWordSpace.Replace(input, " ");
		input = MultiSpace.Replace(input, " ");
		return input.Trim();
	}

	public static string DigitFold(string normalized)
	{
		if (!normalized.Contains("level", StringComparison.Ordinal))
		{
			StringBuilder stringBuilder = new StringBuilder(normalized.Length);
			foreach (char c in normalized)
			{
				StringBuilder stringBuilder2 = stringBuilder;
				stringBuilder2.Append(c switch
				{
					'0' => 'o', 
					'1' => 'l', 
					'5' => 's', 
					'8' => 'b', 
					_ => c, 
				});
			}
			return stringBuilder.ToString();
		}
		return normalized;
	}

	public static string? ExtractLevel(string normalized)
	{
		Match match = Regex.Match(normalized, "\\blevel\\s+(\\d{1,2})\\b");
		if (match.Success)
		{
			string text = match.Groups[1].Value.TrimStart('0');
			if (text == null || text.Length <= 0)
			{
				return "0";
			}
			return text;
		}
		return null;
	}
}
