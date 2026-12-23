namespace RemnantPriceCheck.Capture;

public sealed record BgraImage(int Width, int Height, byte[] Pixels)
{
	public int Stride => Width * 4;
}
