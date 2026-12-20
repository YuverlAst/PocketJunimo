namespace PocketJunimo.Core;

/// <summary>
/// 星露谷核心区域步行耗时估算器（单位：游戏分钟，10 游戏分钟 ≈ 现实 7 秒）。
/// 纯 C# 零 Game1 依赖，毫秒级本地计算后作为精简上下文喂给 AI 参谋，避免过早空跑或来回折返。
/// </summary>
public static class TravelTimeEstimator
{
    public enum Hub
    {
        Farm,
        Town,
        Mountain,
        Forest,
        Beach,
        Woods,
        Railroad,
        Desert,
        CustomRemote
    }

    private static readonly Dictionary<(Hub, Hub), int> DirectMinutes = new()
    {
        [(Hub.Farm, Hub.Town)] = 40,
        [(Hub.Farm, Hub.Mountain)] = 40,
        [(Hub.Farm, Hub.Forest)] = 20,
        [(Hub.Farm, Hub.Beach)] = 60,
        [(Hub.Farm, Hub.Woods)] = 50,
        [(Hub.Farm, Hub.Railroad)] = 50,
        [(Hub.Farm, Hub.Desert)] = 30,

        [(Hub.Town, Hub.Mountain)] = 30,
        [(Hub.Town, Hub.Forest)] = 30,
        [(Hub.Town, Hub.Beach)] = 20,
        [(Hub.Town, Hub.Woods)] = 60,
        [(Hub.Town, Hub.Railroad)] = 50,
        [(Hub.Town, Hub.Desert)] = 50,

        [(Hub.Mountain, Hub.Forest)] = 60,
        [(Hub.Mountain, Hub.Beach)] = 50,
        [(Hub.Mountain, Hub.Woods)] = 80,
        [(Hub.Mountain, Hub.Railroad)] = 20,
        [(Hub.Mountain, Hub.Desert)] = 60,

        [(Hub.Forest, Hub.Beach)] = 50,
        [(Hub.Forest, Hub.Woods)] = 30,
        [(Hub.Forest, Hub.Railroad)] = 70,
        [(Hub.Forest, Hub.Desert)] = 40,

        [(Hub.Beach, Hub.Woods)] = 80,
        [(Hub.Beach, Hub.Railroad)] = 70,
        [(Hub.Beach, Hub.Desert)] = 70,

        [(Hub.Woods, Hub.Railroad)] = 90,
        [(Hub.Woods, Hub.Desert)] = 70,

        [(Hub.Railroad, Hub.Desert)] = 70
    };

    public static Hub MapToHub(string? internalLocationName)
    {
        if (string.IsNullOrWhiteSpace(internalLocationName))
            return Hub.Farm;

        string loc = internalLocationName.Trim();
        if (loc.StartsWith("UndergroundMine", StringComparison.OrdinalIgnoreCase))
            return Hub.Mountain;
        if (loc.StartsWith("Shed", StringComparison.OrdinalIgnoreCase) ||
            loc.StartsWith("Big Shed", StringComparison.OrdinalIgnoreCase) ||
            loc.StartsWith("Coop", StringComparison.OrdinalIgnoreCase) ||
            loc.StartsWith("Barn", StringComparison.OrdinalIgnoreCase))
            return Hub.Farm;

        // 兼容 SVE 等大型扩展 Mod 的自定义地图：核心生活区归入对应枢纽，未知远郊图不再误算为“镇广场10分钟”
        if (loc.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase))
        {
            string lowerCustom = loc.ToLowerInvariant();
            if (lowerCustom.Contains("bluemoon") || lowerCustom.Contains("forestwest") ||
                lowerCustom.Contains("andy") || lowerCustom.Contains("aurora") || lowerCustom.Contains("fairhaven"))
                return Hub.Forest;
            if (lowerCustom.Contains("jenkins") || lowerCustom.Contains("shearwater") || lowerCustom.Contains("towneast"))
                return Hub.Town;
            if (lowerCustom.Contains("adventurersummit") || lowerCustom.Contains("guild"))
                return Hub.Mountain;
            return Hub.CustomRemote;
        }

        return loc.ToLowerInvariant() switch
        {
            "farm" or "farmhouse" or "farmcave" or "greenhouse" or "busstop" or "backwoods" => Hub.Farm,
            "mountain" or "mine" or "sciencehouse" or "sebastianroom" or "adventurerguild" or "tent" => Hub.Mountain,
            "forest" or "animalshop" or "leahhouse" or "wizardhouse" => Hub.Forest,
            "woods" => Hub.Woods,
            "beach" or "fishshop" or "elliotthouse" => Hub.Beach,
            "railroad" or "bathhouse_entry" or "bathhouse_pool" => Hub.Railroad,
            "desert" or "sandyhouse" or "skullcave" => Hub.Desert,
            _ => Hub.Town
        };
    }

    public static int EstimateMinutes(string? fromInternal, string? toInternal, bool hasHorse = false)
    {
        Hub a = MapToHub(fromInternal);
        Hub b = MapToHub(toInternal);
        if (a == b && a != Hub.CustomRemote)
            return 10;
        if (a == Hub.CustomRemote && b == Hub.CustomRemote &&
            string.Equals(fromInternal?.Trim(), toInternal?.Trim(), StringComparison.OrdinalIgnoreCase))
            return 10;

        int raw = (a == Hub.CustomRemote || b == Hub.CustomRemote)
            ? 50
            : (DirectMinutes.TryGetValue((a, b), out int m1)
                ? m1
                : (DirectMinutes.TryGetValue((b, a), out int m2) ? m2 : 40));

        if (!hasHorse)
            return raw;

        int mounted = (int)(Math.Round(raw * 0.75 / 10.0) * 10);
        return Math.Max(10, mounted);
    }

    /// <summary>生成极精简的一行区域耗时摘要，供 AI 参谋快速判断顺路与否。</summary>
    public static string BuildCompactSummary(string? currentInternalLocation, bool hasHorse = false)
    {
        Hub here = MapToHub(currentInternalLocation);
        var targets = new (Hub hub, string label)[]
        {
            (Hub.Farm, "农场"),
            (Hub.Town, "镇广场"),
            (Hub.Mountain, "矿井"),
            (Hub.Forest, "煤矿森林"),
            (Hub.Beach, "海滩")
        };

        var parts = new List<string>();
        foreach (var (hub, label) in targets)
        {
            if (hub == here)
                continue;
            int mins = EstimateMinutes(currentInternalLocation, hub.ToString(), hasHorse);
            parts.Add($"去{label}约{mins}分");
        }

        string mode = hasHorse ? "骑马" : "步行";
        return $"{mode}：{string.Join(" / ", parts)}";
    }
}
