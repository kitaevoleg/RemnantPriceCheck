namespace RemnantPriceCheck;

public sealed record OcrLineBox(string Text, double Left, double Top, double Right, double Bottom)
{
	public double CenterY => (Top + Bottom) / 2.0;

	public double Height => Bottom - Top;
}
