using StardewValley;
using StardewValley.GameData.Locations;

namespace PocketJunimo.Core;

/// <summary>
/// 直接从星露谷 1.6 原生 Data/Fish 与 Data/Locations 解析任意鱼类（含原版全部鱼与 SVE 等模组鱼）的
/// 真实出没水域、季节、时段与天气，替代无意义的物品科普描述。
/// </summary>
public static class FishDataResolver
{
    public sealed record ParsedFishInfo(
        bool IsTrap,
        string TrapWaterType,
        string TimeWindowsZh,
        string SeasonsZh,
        string WeatherZh);

    /// <summary>从运行时游戏数据动态解析鱼类获取线索（覆盖全部原版与模组鱼）。</summary>
    public static bool TryResolveFromGameData(
        string bareItemId,
        string displayName,
        out string level1,
        out string level2)
    {
        level1 = "";
        level2 = "";
        if (string.IsNullOrWhiteSpace(bareItemId))
            return false;

        ParsedFishInfo? parsed = null;
        try
        {
            var fishData = DataLoader.Fish(Game1.content);
            if (fishData is not null && fishData.TryGetValue(bareItemId, out string? rawLine))
                parsed = ParseFishDataLine(rawLine);
        }
        catch
        {
            // 忽略异常，继续尝试从 Locations 兜底
        }

        var locations = new List<string>();
        var magicBaitOnlyLocations = new List<string>();
        try
        {
            var locMap = DataLoader.Locations(Game1.content);
            if (locMap is not null)
            {
                string qualifiedId = $"(O){bareItemId}";
                foreach (var (locKey, locData) in locMap)
                {
                    if (string.IsNullOrWhiteSpace(locKey)
                        || locKey.Equals("Default", StringComparison.OrdinalIgnoreCase)
                        || locKey.Equals("Temp", StringComparison.OrdinalIgnoreCase)
                        || locKey.StartsWith("Farm", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (locData?.Fish is null || locData.Fish.Count == 0)
                        continue;

                    foreach (var spawn in locData.Fish)
                    {
                        if (!MatchesFishId(spawn, bareItemId, qualifiedId))
                            continue;

                        string readable = FormatLocationWithArea(locKey, spawn.FishAreaId, locData);
                        if (string.IsNullOrWhiteSpace(readable))
                            continue;

                        var targetList = spawn.RequireMagicBait ? magicBaitOnlyLocations : locations;
                        if (!targetList.Contains(readable, StringComparer.Ordinal))
                            targetList.Add(readable);
                    }
                }
            }
        }
        catch
        {
            // 忽略异常
        }

        if (locations.Count == 0 && magicBaitOnlyLocations.Count > 0)
            locations.AddRange(magicBaitOnlyLocations);

        return FormatFishHints(displayName, parsed, locations, out level1, out level2);
    }

    public static ParsedFishInfo? ParseFishDataLine(string? rawLine)
    {
        if (string.IsNullOrWhiteSpace(rawLine))
            return null;

        string[] parts = rawLine.Split('/');
        if (parts.Length >= 5 && parts[1].Trim().Equals("trap", StringComparison.OrdinalIgnoreCase))
        {
            string water = parts[4].Trim().ToLowerInvariant() switch
            {
                "ocean" => "海滩水域",
                "freshwater" => "河流/湖泊/农场池塘",
                _ => "任意水域"
            };
            return new ParsedFishInfo(true, water, "", "全季", "不限");
        }

        if (parts.Length < 8)
            return null;

        string timeWindows = FormatTimeWindows(parts[5]);
        string seasons = FormatSeasons(parts[6]);
        string weather = parts[7].Trim().ToLowerInvariant() switch
        {
            "sunny" => "晴天",
            "rainy" => "雨天",
            _ => "不限"
        };

        return new ParsedFishInfo(false, "", timeWindows, seasons, weather);
    }

    public static bool FormatFishHints(
        string displayName,
        ParsedFishInfo? parsed,
        IReadOnlyList<string> locations,
        out string level1,
        out string level2)
    {
        level1 = "";
        level2 = "";

        if (parsed is null && (locations is null || locations.Count == 0))
            return false;

        string name = string.IsNullOrWhiteSpace(displayName) ? "该鱼" : displayName;

        if (parsed is { IsTrap: true })
        {
            level1 = $"使用蟹笼捕获（{parsed.TrapWaterType}）。";
            level2 = $"{name}：在{parsed.TrapWaterType}放置蟹笼捕获（需装鱼饵）。";
            return true;
        }

        var topLocs = CollapseIslandDuplicates(locations ?? Array.Empty<string>()).Take(4).ToList();
        string locPart = topLocs.Count > 0 ? string.Join("、", topLocs) : "对应水域";
        string seasonPart = !string.IsNullOrWhiteSpace(parsed?.SeasonsZh) ? parsed.SeasonsZh : "";

        level1 = !string.IsNullOrWhiteSpace(seasonPart)
            ? $"前往{locPart}垂钓（{seasonPart}）。"
            : $"前往{locPart}垂钓。";

        var detailParts = new List<string>();
        if (topLocs.Count > 0)
            detailParts.Add($"地点：{locPart}");
        if (!string.IsNullOrWhiteSpace(seasonPart))
            detailParts.Add($"季节：{seasonPart}");
        if (!string.IsNullOrWhiteSpace(parsed?.TimeWindowsZh))
            detailParts.Add($"时段：{parsed.TimeWindowsZh}");
        if (!string.IsNullOrWhiteSpace(parsed?.WeatherZh))
            detailParts.Add($"天气：{parsed.WeatherZh}");

        level2 = detailParts.Count > 0
            ? $"{name}：{string.Join("；", detailParts)}。"
            : "";

        return !string.IsNullOrWhiteSpace(level2);
    }

    private static bool MatchesFishId(SpawnFishData spawn, string bareItemId, string qualifiedId)
    {
        if (string.Equals(spawn.ItemId, qualifiedId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(spawn.ItemId, bareItemId, StringComparison.OrdinalIgnoreCase))
            return true;

        if (spawn.RandomItemId is not null)
        {
            foreach (string id in spawn.RandomItemId)
            {
                if (string.Equals(id, qualifiedId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(id, bareItemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    private static string FormatLocationWithArea(string locKey, string? fishAreaId, LocationData locData)
    {
        if (locKey.StartsWith("UndergroundMine", StringComparison.OrdinalIgnoreCase))
        {
            string floor = locKey["UndergroundMine".Length..];
            return int.TryParse(floor, out int f) ? $"矿井{f}层" : "矿井内";
        }

        string baseName = LocationNameMapper.GetReadableName(locKey);
        if (baseName == "鹈鹕镇广场")
            baseName = "鹈鹕镇河流";
        else if (baseName == "山区/矿井外")
            baseName = "山区湖泊";

        if (!string.IsNullOrWhiteSpace(fishAreaId))
        {
            string areaZh = fishAreaId.Trim().ToLowerInvariant() switch
            {
                "river" => "河流",
                "pond" => "池塘",
                "lake" => "湖泊",
                "ocean" => "海边",
                _ => ""
            };
            if (!string.IsNullOrEmpty(areaZh) && !baseName.Contains(areaZh, StringComparison.Ordinal))
                return $"{baseName}({areaZh})";
        }

        return baseName;
    }

    private static List<string> CollapseIslandDuplicates(IReadOnlyList<string> locations)
    {
        var result = new List<string>();
        bool addedIsland = false;
        foreach (string loc in locations)
        {
            if (loc.StartsWith("姜岛", StringComparison.Ordinal))
            {
                if (!addedIsland)
                {
                    result.Add("姜岛");
                    addedIsland = true;
                }
                continue;
            }
            if (!result.Contains(loc, StringComparer.Ordinal))
                result.Add(loc);
        }
        return result;
    }

    private static string FormatTimeWindows(string rawTimes)
    {
        var tokens = rawTimes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var windows = new List<string>();
        for (int i = 0; i + 1 < tokens.Length; i += 2)
        {
            if (int.TryParse(tokens[i], out int start) && int.TryParse(tokens[i + 1], out int end))
                windows.Add($"{FormatClock(start)}-{FormatClock(end)}");
        }
        return string.Join(" / ", windows);
    }

    private static string FormatClock(int time)
    {
        int h = (time / 100) % 24;
        int m = time % 100;
        return $"{h:00}:{m:00}";
    }

    private static string FormatSeasons(string rawSeasons)
    {
        var list = rawSeasons.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim().ToLowerInvariant() switch
            {
                "spring" => "春",
                "summer" => "夏",
                "fall" => "秋",
                "winter" => "冬",
                _ => ""
            })
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct()
            .ToList();

        if (list.Count == 4)
            return "全季";
        return string.Join("/", list);
    }
}
