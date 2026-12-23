namespace RemnantPriceCheck;

public sealed record ParsedRow(string NormalizedName, string RawText, int CenterY, int Multiplier, bool MultiplierExplicit, int BracketCount);
