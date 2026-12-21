using PocketJunimo.Knowledge;

namespace PocketJunimo.Core;

/// <summary>
/// 社区中心收集包解析与仓库匹配纯逻辑（与游戏运行库解耦，支持单元测试）。
/// </summary>
public static class BundleExtractPlanner
{
    public sealed record BundleSlotRequirement(
        string AreaNameZh,
        string BundleName,
        string BareItemId,
        int RequiredCount,
        int MinQuality);

    public sealed record CandidateStack(
        int Index,
        int Stack,
        int Quality,
        string SourceLabel);

    public static string MapAreaNameZh(string rawAreaName) => (rawAreaName ?? "").Trim() switch
    {
        "Crafts Room" => "工艺室",
        "Pantry" => "茶水间",
        "Fish Tank" => "鱼缸",
        "Boiler Room" => "锅炉房",
        "Bulletin Board" => "布告栏",
        "Vault" => "金库",
        _ => rawAreaName ?? ""
    };

    /// <summary>
    /// 解析单个收集包数据，自动跳过已完成收集包（completedSlots >= requiredSlots）与金币槽位（-1）。
    /// </summary>
    public static List<BundleSlotRequirement> ParseUncompletedBundleSlots(
        string bundleKey,
        string bundleValue,
        bool[]? slots)
    {
        var result = new List<BundleSlotRequirement>();
        if (string.IsNullOrWhiteSpace(bundleKey) || string.IsNullOrWhiteSpace(bundleValue) || slots is null)
            return result;

        string[] keyParts = bundleKey.Split('/');
        if (keyParts.Length < 2)
            return result;

        string areaRaw = keyParts[0].Trim();
        if (areaRaw.Equals("Vault", StringComparison.OrdinalIgnoreCase))
            return result;

        // Value 格式："EnglishName/Reward/ItemId Count Quality .../Color/RequiredSlotCount/Unknown/LocalizedName"
        string[] fields = bundleValue.Split('/');
        if (fields.Length < 3)
            return result;

        string[] tokens = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int totalSlotDefs = tokens.Length / 3;
        if (totalSlotDefs <= 0)
            return result;

        // 若收集包已达到所需提交格数（如工匠收集包 12 选 6 已交满 6 格），则整个包已完成，不再提示剩余格
        int requiredSlots = fields.Length >= 5 && int.TryParse(fields[4], out int req) && req > 0
            ? req
            : totalSlotDefs;
        int completedSlots = slots.Count(s => s);
        if (completedSlots >= requiredSlots)
            return result;

        string areaZh = MapAreaNameZh(areaRaw);
        string bundleName = fields.Length >= 7 && !string.IsNullOrWhiteSpace(fields[6])
            ? fields[6].Trim()
            : fields[0].Trim();

        int slotIdx = 0;
        for (int i = 0; i + 2 < tokens.Length; i += 3, slotIdx++)
        {
            if (slotIdx >= slots.Length || slots[slotIdx])
                continue;

            string rawId = tokens[i];
            if (rawId.StartsWith("-", StringComparison.Ordinal))
                continue;

            int count = int.TryParse(tokens[i + 1], out int parsedCount) && parsedCount > 0 ? parsedCount : 1;
            int minQuality = int.TryParse(tokens[i + 2], out int parsedQ) && parsedQ >= 0 ? parsedQ : 0;
            string bareId = GuideRepository.StripItemQualifier(rawId);
            if (string.IsNullOrWhiteSpace(bareId))
                continue;

            result.Add(new BundleSlotRequirement(areaZh, bundleName, bareId, count, minQuality));
        }

        return result;
    }

    /// <summary>
    /// 从仓库候选堆叠中按“满足最低品质前提下优先低星级（不浪费铱星交普通献祭）”排序并挑选足够数量的堆叠。
    /// 若背包+仓库总数不足 requiredCount 或背包已经够交，返回空列表。
    /// </summary>
    public static List<CandidateStack> SelectStacksForRequirement(
        int requiredCount,
        int inBackpackQualifyingCount,
        int minQuality,
        IEnumerable<CandidateStack> chestCandidates)
    {
        int stillNeed = requiredCount - inBackpackQualifyingCount;
        if (stillNeed <= 0)
            return new List<CandidateStack>();

        var qualifying = chestCandidates
            .Where(c => c.Stack > 0 && c.Quality >= minQuality)
            .OrderBy(c => c.Quality)
            .ThenBy(c => c.SourceLabel, StringComparer.CurrentCulture)
            .ToList();

        if (qualifying.Sum(c => c.Stack) < stillNeed)
            return new List<CandidateStack>();

        var picked = new List<CandidateStack>();
        int remaining = stillNeed;
        foreach (var stack in qualifying)
        {
            picked.Add(stack);
            remaining -= stack.Stack;
            if (remaining <= 0)
                break;
        }
        return picked;
    }

    public sealed record BundleExtractGroup(
        string AreaName,
        string BundleName,
        List<BundleExtractItem> Items);

    /// <summary>按「房间 + 收集包」分组，便于玩家一次只提取单个收集包所需材料，避免背包堆满难找对应房间。</summary>
    public static List<BundleExtractGroup> GroupByBundle(IReadOnlyList<BundleExtractItem>? items)
    {
        if (items is null || items.Count == 0)
            return new List<BundleExtractGroup>();

        return items
            .GroupBy(
                i => (Area: i.AreaName ?? "", Bundle: i.BundleName ?? ""),
                (key, grp) => new BundleExtractGroup(key.Area, key.Bundle, grp.ToList()))
            .OrderBy(g => g.AreaName, StringComparer.CurrentCulture)
            .ThenBy(g => g.BundleName, StringComparer.CurrentCulture)
            .ToList();
    }
}
