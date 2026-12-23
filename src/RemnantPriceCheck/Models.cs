namespace RemnantPriceCheck;

public sealed record PriceEntry(string Name, decimal Exalted, decimal Divine, bool HasMarketData = true);

public sealed record OcrLineBox(string Text, double Left, double Top, double Right, double Bottom)
{
    public double CenterY => (Top + Bottom) / 2.0;
    public double Height => Bottom - Top;
}

public sealed record ParsedRow(
    string NormalizedName,
    string RawText,
    int CenterY,
    int Multiplier,
    bool MultiplierExplicit,
    int BracketCount);

public sealed record PricedRow(
    int CenterY,
    string RawText,
    string MatchedName,
    decimal ExaltedUnit,
    decimal DivineUnit,
    bool HasPrice,
    bool ExactMatch,
    int Multiplier,
    bool MultiplierExplicit)
{
    public int EffectiveQuantity => MultiplierExplicit && Multiplier > 1 ? Multiplier : 1;
    public decimal TotalExalted => ExaltedUnit * EffectiveQuantity;
    public decimal TotalDivine => DivineUnit * EffectiveQuantity;
}

public sealed record OverlaySnapshot(
    bool Visible,
    bool PanelOpen,
    bool Reading,
    IReadOnlyList<PricedRow> Rows,
    IReadOnlyList<OcrLineBox> DebugLines,
    double MeanBrightness,
    string StatusText);
