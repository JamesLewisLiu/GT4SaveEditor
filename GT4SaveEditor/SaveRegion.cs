using System.Collections.Generic;
using Humanizer;
using PDTools.Enums.PS2;
using PDTools.SaveFile.GT4;

namespace GT4SaveEditor;

// PDTools uses the type for the binary layout. The memory-card filename identifies the disc.
internal sealed record SaveRegion(string GameDataName, GT4SaveType Type, string DisplayName,
    string Database, string Lineup)
{
    private const string Asia = "BISCAJ-30007GAMEDATA";
    private const string China = "BCSCCS-60002GAMEDATA";

    public static IReadOnlyDictionary<string, SaveRegion> All { get; } = RegisterRegions();

    private static Dictionary<string, SaveRegion> RegisterRegions()
    {
        var regions = new Dictionary<string, SaveRegion>();
        foreach (var (name, type) in GT4Save.GameDataRegionNames)
        {
            var (catalog, lineup) = type switch
            {
                GT4SaveType.GT4_EU => ("EU", "EU"),
                GT4SaveType.GT4_US => ("US", "US"),
                GT4SaveType.GT4_JP => ("JP", "JP"),
                GT4SaveType.GT4_KR => ("KR", "KR"),
                GT4SaveType.GT4O_US => ("PREMIUM_US", "US"),
                GT4SaveType.GT4O_JP => ("PREMIUM_JP", "JP"),
                _ => throw new System.NotSupportedException($"Unknown save type: {type}")
            };
            regions.Add(name, new SaveRegion(name, type, type.Humanize(), catalog, lineup));
        }

        // The JP and KR race tables have the same record order as Asia and China respectively.
        // Register with PDTools so all directory-based operations recognize the original files.
        RegisterRetail(new(Asia, GT4SaveType.GT4_JP, "GT4 Asia (SCAJ-30007)", "JP", "JP"));
        RegisterRetail(new(China, GT4SaveType.GT4_KR, "GT4 China (SCCS-60002)", "KR", "CN"));
        return regions;

        void RegisterRetail(SaveRegion region)
        {
            GT4Save.GameDataRegionNames.Add(region.GameDataName, region.Type);
            regions.Add(region.GameDataName, region);
        }
    }

    public string DatabasePath => $"Resources/Databases/GT4_{Database}2560.sqlite";
    public string LineupPath => $"Resources/UsedCarLineups/GT4_{Lineup}_UCD.txt";

    public GT4Save ConvertFrom(GT4Save source)
    {
        var result = new GT4Save();
        source.CopyTo(result);
        result.ConvertToType(Type);
        // ConvertToType picks the first filename for a type; two retail pairs share a layout.
        result.GameDataName = GameDataName;
        if (GameDataName == Asia)
        {
            result.GameData.Option.GameZone.GameZoneType = GameZoneType.JP;
            result.GameData.Option.language = Locale.TW;
        }
        else if (GameDataName == China)
        {
            result.GameData.Option.GameZone.GameZoneType = GameZoneType.CN;
            result.GameData.Option.language = Locale.CN;
        }
        return result;
    }
}
