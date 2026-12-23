using System;
using System.IO;

namespace RemnantPriceCheck;

public static class AppPaths
{
	public static string DataDir { get; } = 
#if PORTABLE
        Path.Combine(AppContext.BaseDirectory, "Data");
#else
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RemnantPriceCheck");
#endif

	public static string ConfigFile => Path.Combine(DataDir, "config.json");

	public static string CustomPricesFile => Path.Combine(DataDir, "custom_prices.json");

	public static string LogFile => Path.Combine(DataDir, "activity.log");

	public static string DebugOcrImage => Path.Combine(DataDir, "debug_ocr.png");

	public static void EnsureDataDir()
	{
		Directory.CreateDirectory(DataDir);
	}
}

