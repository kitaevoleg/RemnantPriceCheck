namespace RemnantPriceCheck;

public sealed record PricedRow(int CenterY, string RawText, string MatchedName, decimal ExaltedUnit, decimal DivineUnit, bool HasPrice, bool ExactMatch, int Multiplier, bool MultiplierExplicit)
{
	public int EffectiveQuantity
	{
		get
		{
			if (!MultiplierExplicit || Multiplier <= 1)
			{
				return 1;
			}
			return Multiplier;
		}
	}

	public decimal TotalExalted => ExaltedUnit * (decimal)EffectiveQuantity;

	public decimal TotalDivine => DivineUnit * (decimal)EffectiveQuantity;
}
