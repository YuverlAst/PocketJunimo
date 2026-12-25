using StardewValley;
using StardewValley.Locations;

namespace PocketJunimo.Core;

/// <summary>
/// 社区中心收集包与博物馆待捐藏品的单次穿透扫描器：
/// 在单次快照中只读取一次收集包数据与一次博物馆可捐判定，供每日上下文、可提取列表与 NPC 礼物惜售共享。
/// </summary>
public static class BundleAndMuseumScanner
{
    public static List<BundleExtractPlanner.BundleSlotRequirement> ReadUncompletedBundleRequirements()
    {
        var reqs = new List<BundleExtractPlanner.BundleSlotRequirement>();
        try
        {
            if (Game1.MasterPlayer.hasCompletedCommunityCenter() || Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember"))
                return reqs;

            if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter cc)
                return reqs;

            var bundleData = Game1.netWorldState.Value.BundleData;
            foreach (var kv in bundleData)
            {
                string[] keyParts = kv.Key.Split('/');
                if (keyParts.Length < 2 || !int.TryParse(keyParts[1], out int bundleIndex))
                    continue;

                if (!cc.bundles.TryGetValue(bundleIndex, out bool[]? slots))
                    continue;

                reqs.AddRange(BundleExtractPlanner.ParseUncompletedBundleSlots(kv.Key, kv.Value, slots));
            }
        }
        catch
        {
            // 献祭数据读取异常时不阻断主流程
        }

        return reqs;
    }

    public static HashSet<string> ExtractMissingBundleItemIds(
        IReadOnlyList<BundleExtractPlanner.BundleSlotRequirement> requirements)
    {
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var req in requirements)
            missing.Add(req.BareItemId);
        return missing;
    }

    public static Dictionary<string, int> BuildBundleRequiredCountMap(
        IReadOnlyList<BundleExtractPlanner.BundleSlotRequirement> requirements)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var req in requirements)
        {
            if (!map.TryGetValue(req.BareItemId, out int prev) || req.RequiredCount > prev)
                map[req.BareItemId] = req.RequiredCount;
        }
        return map;
    }

    public static List<string> ReadUncompletedRoomBundleSummaries(string targetAreaRaw)
    {
        var list = new List<string>();
        try
        {
            if (Game1.MasterPlayer.hasCompletedCommunityCenter() || Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember"))
                return list;

            if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter cc)
                return list;

            var bundleData = Game1.netWorldState.Value.BundleData;
            foreach (var kv in bundleData)
            {
                string[] keyParts = kv.Key.Split('/');
                if (keyParts.Length < 2
                    || !keyParts[0].Trim().Equals(targetAreaRaw, StringComparison.OrdinalIgnoreCase)
                    || !int.TryParse(keyParts[1], out int bundleIndex))
                    continue;

                if (!cc.bundles.TryGetValue(bundleIndex, out bool[]? slots))
                    continue;

                string[] fields = kv.Value.Split('/');
                if (fields.Length < 3)
                    continue;

                string[] tokens = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int totalDefs = tokens.Length / 3;
                if (totalDefs <= 0)
                    continue;

                int requiredSlots = fields.Length >= 5 && int.TryParse(fields[4], out int req) && req > 0
                    ? req
                    : totalDefs;
                int completedSlots = slots.Count(s => s);
                if (completedSlots >= requiredSlots)
                    continue;

                string bundleName = fields.Length >= 7 && !string.IsNullOrWhiteSpace(fields[6])
                    ? fields[6].Trim()
                    : fields[0].Trim();
                int remain = requiredSlots - completedSlots;
                list.Add($"{bundleName}(差{remain}格)");
            }
        }
        catch
        {
            // 忽略异常
        }

        return list;
    }

    public static List<BundleExtractItem> BuildReadyBundleExtractItems(
        List<OwnedItemRecord> ownedItems,
        IReadOnlyList<BundleExtractPlanner.BundleSlotRequirement> requirements)
    {
        var ready = new List<BundleExtractItem>();
        if (ownedItems is null || ownedItems.Count == 0 || requirements.Count == 0)
            return ready;

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var req in requirements)
        {
            string dedupKey = $"{req.BundleName}|{req.BareItemId}|{req.MinQuality}";
            if (!seenKeys.Add(dedupKey))
                continue;

            var matching = ownedItems
                .Where(o => string.Equals(o.BareItemId, req.BareItemId, StringComparison.OrdinalIgnoreCase)
                    && o.Quality >= req.MinQuality)
                .ToList();
            if (matching.Count == 0)
                continue;

            int inBackpack = matching.Where(m => m.IsInBackpack).Sum(m => m.Stack);
            var chestRecords = matching
                .Where(m => !m.IsInBackpack && m.SourceChest is not null && m.Item is not null && m.Stack > 0)
                .ToList();
            if (chestRecords.Count == 0)
                continue;

            var candidates = chestRecords
                .Select((r, idx) => new BundleExtractPlanner.CandidateStack(idx, r.Stack, r.Quality, r.ContainerLabel))
                .ToList();
            var picked = BundleExtractPlanner.SelectStacksForRequirement(
                req.RequiredCount,
                inBackpack,
                req.MinQuality,
                candidates);
            if (picked.Count == 0)
                continue;

            var firstRec = chestRecords[picked[0].Index];
            string displayName = !string.IsNullOrWhiteSpace(firstRec.DisplayName)
                ? firstRec.DisplayName
                : (ItemRegistry.GetData($"(O){req.BareItemId}")?.DisplayName ?? req.BareItemId);

            ready.Add(new BundleExtractItem
            {
                AreaName = req.AreaNameZh,
                BundleName = req.BundleName,
                ItemId = req.BareItemId,
                DisplayName = displayName,
                RequiredCount = req.RequiredCount,
                InBackpackCount = inBackpack,
                MinQuality = req.MinQuality,
                SourceLabel = string.Join("+", picked.Select(p => p.SourceLabel).Distinct()),
                ChestStacks = picked.Select(p =>
                {
                    var rec = chestRecords[p.Index];
                    return new BundleChestStackRef
                    {
                        SourceLabel = rec.ContainerLabel,
                        Stack = rec.Stack,
                        Quality = rec.Quality,
                        SourceChestRef = rec.SourceChest,
                        SourceLocationRef = rec.SourceLocation,
                        SourceItemRef = rec.Item
                    };
                }).ToList()
            });
        }

        return ready;
    }

    /// <summary>
    /// 按 BareItemId 去重，一次性判定玩家所有已持有物品中哪些尚未捐给博物馆。
    /// </summary>
    public static HashSet<string> ScanMuseumSuitableBareIds(List<OwnedItemRecord> ownedItems)
    {
        var suitableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (ownedItems is null || ownedItems.Count == 0)
            return suitableIds;

        if (Game1.getLocationFromName("ArchaeologyHouse") is not LibraryMuseum museum)
            return suitableIds;

        var checkedBareIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rec in ownedItems)
        {
            if (string.IsNullOrWhiteSpace(rec.BareItemId) || rec.Stack <= 0 || rec.Item is null)
                continue;
            if (!checkedBareIds.Add(rec.BareItemId))
                continue;

            try
            {
                if (museum.isItemSuitableForDonation(rec.Item))
                    suitableIds.Add(rec.BareItemId);
            }
            catch
            {
                // 忽略异常物品判定
            }
        }

        return suitableIds;
    }

    public static List<BundleExtractItem> BuildReadyMuseumExtractItems(
        List<OwnedItemRecord> ownedItems,
        HashSet<string> museumSuitableBareIds)
    {
        var ready = new List<BundleExtractItem>();
        if (ownedItems is null || ownedItems.Count == 0 || museumSuitableBareIds.Count == 0)
            return ready;

        foreach (var group in ownedItems
            .Where(o => !string.IsNullOrWhiteSpace(o.BareItemId) && o.Stack > 0 && museumSuitableBareIds.Contains(o.BareItemId))
            .GroupBy(o => o.BareItemId, StringComparer.OrdinalIgnoreCase))
        {
            // 背包里已经带着一件待捐品就无需从箱子重复提取
            if (group.Any(o => o.IsInBackpack))
                continue;

            var chestRecords = group
                .Where(o => !o.IsInBackpack && o.SourceChest is not null && o.Item is not null)
                .ToList();
            if (chestRecords.Count == 0)
                continue;

            var candidates = chestRecords
                .Select((r, idx) => new BundleExtractPlanner.CandidateStack(idx, r.Stack, r.Quality, r.ContainerLabel))
                .ToList();
            var picked = BundleExtractPlanner.SelectStacksForRequirement(1, 0, 0, candidates);
            if (picked.Count == 0)
                continue;

            var firstRec = chestRecords[picked[0].Index];
            string displayName = !string.IsNullOrWhiteSpace(firstRec.DisplayName)
                ? firstRec.DisplayName
                : (ItemRegistry.GetData($"(O){group.Key}")?.DisplayName ?? group.Key);

            ready.Add(new BundleExtractItem
            {
                AreaName = "博物馆",
                BundleName = "未捐藏品",
                ItemId = group.Key,
                DisplayName = displayName,
                RequiredCount = 1,
                InBackpackCount = 0,
                MinQuality = 0,
                SourceLabel = firstRec.ContainerLabel,
                ChestStacks = new List<BundleChestStackRef>
                {
                    new()
                    {
                        SourceLabel = firstRec.ContainerLabel,
                        Stack = firstRec.Stack,
                        Quality = firstRec.Quality,
                        SourceChestRef = firstRec.SourceChest,
                        SourceLocationRef = firstRec.SourceLocation,
                        SourceItemRef = firstRec.Item
                    }
                }
            });
        }

        return ready
            .OrderBy(i => i.DisplayName, StringComparer.CurrentCulture)
            .ToList();
    }
}
