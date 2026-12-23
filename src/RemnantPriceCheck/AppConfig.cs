using System.IO;
using System.Text.Json;

namespace RemnantPriceCheck;

public sealed class AppConfig
{
    public string LeagueName { get; set; } = "Conquerors of Wraeclast";
    public string GameLanguageTag { get; set; } = "en-US";
    public int RegionX { get; set; }
    public int RegionY { get; set; }
    public int RegionWidth { get; set; }
    public int RegionHeight { get; set; }

    // Region position relative to the game window's client area (so moving the window keeps it aligned).
    public bool RegionRelativeToClient { get; set; }
    public int RelOffsetX { get; set; }
    public int RelOffsetY { get; set; }
    public int RefClientWidth { get; set; }
    public int RefClientHeight { get; set; }

    public bool TrackGameWindowPosition { get; set; } = true;
    public bool OnlyWhenGameForeground { get; set; } = true;
    public double LeftCropFraction { get; set; } = 0.30;
    public double RightTrimFraction { get; set; } = 0.02;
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
                var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(AppPaths.ConfigFile),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (cfg is not null) return cfg;
            }
        }
        catch
        {
            // Corrupted config: fall back to defaults rather than failing startup.
        }
        return new AppConfig();
    }

    public void Save()
    {
        AppPaths.EnsureDataDir();
        var tmp = AppPaths.ConfigFile + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, AppPaths.ConfigFile, overwrite: true);
    }
}
