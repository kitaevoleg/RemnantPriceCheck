using System.IO;
using System.Text.Json;

namespace RemnantPriceCheck;

public sealed class AppConfig
{
    public bool RumoursEnabled { get; set; }

	public string LeagueName { get; set; } = "Conquerors of Wraeclast";

	public string GameLanguageTag { get; set; } = "en-US";

	public int RegionX { get; set; }

	public int RegionY { get; set; }

	public int RegionWidth { get; set; }

	public int RegionHeight { get; set; }

	public bool RegionRelativeToClient { get; set; }

	public int RelOffsetX { get; set; }

	public int RelOffsetY { get; set; }

	public int RefClientWidth { get; set; }

	public int RefClientHeight { get; set; }

	public bool TrackGameWindowPosition { get; set; } = true;

	public bool OnlyWhenGameForeground { get; set; } = true;

	public double LeftCropFraction { get; set; } = 0.3;

	public double RightTrimFraction { get; set; } = 0.02;

	public bool ShowCurrencyIcons { get; set; } = true;

    public int BadgeFontSize { get; set; } = 16;

    public int OverlayOffsetX { get; set; } = 12;

	public bool DrawInsideRegion { get; set; }

	public bool ShowMatchedNames { get; set; }

	public bool UseBracketCountAsQuantity { get; set; }

	public bool InvertBeforeOcr { get; set; } = true;

	public static AppConfig Load()
	{
		try
		{
			if (File.Exists(AppPaths.ConfigFile))
			{
				AppConfig appConfig = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(AppPaths.ConfigFile), new JsonSerializerOptions
				{
					PropertyNameCaseInsensitive = true,
					ReadCommentHandling = JsonCommentHandling.Skip,
					AllowTrailingCommas = true
				});
				if (appConfig != null)
				{
					return appConfig;
				}
			}
		}
		catch
		{
		}
		return new AppConfig();
	}

	public void Save()
	{
		AppPaths.EnsureDataDir();
		string text = AppPaths.ConfigFile + ".tmp";
		File.WriteAllText(text, JsonSerializer.Serialize(this, new JsonSerializerOptions
		{
			WriteIndented = true
		}));
		File.Move(text, AppPaths.ConfigFile, overwrite: true);
	}
}


