namespace RemnantPriceCheck;

public sealed record PriceEntry(string Name, decimal Exalted, decimal Divine, bool HasMarketData = true);
