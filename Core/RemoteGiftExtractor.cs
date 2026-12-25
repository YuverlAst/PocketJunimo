using StardewValley;
using StardewValley.Objects;

namespace PocketJunimo.Core;

/// <summary>
/// 全图仓库礼物一键提取器（默认关闭，需用户在 GMCM 手动开启）。
/// 严守原子化安全红线：惜售拦截 -> mutex 联机锁 -> 锁内二次校验 -> 先入背包成功再扣原箱 -> 绝不吞物或刷物。
/// </summary>
public static class RemoteGiftExtractor
{
    /// <summary>
    /// 从仓库可送礼列表中挑选最适合一键提取的 1 件礼物：
    /// 优先无冲突日常礼（最爱 > 喜欢，铱>金>银>普通）；若仓库仅有慎送品则兜底返回最佳慎送品供玩家自主决定（UI 会明确提醒）。
    /// </summary>
    public static GiftMatchItem? SelectBestExtractableGift(
        IReadOnlyList<GiftMatchItem> storageGifts,
        out GiftMatchItem? topCautionedGift)
    {
        topCautionedGift = storageGifts
            .Where(g => g.IsCautioned)
            .OrderBy(g => AdvisorRuleEngine.GetCautionSeverity(g.CautionReason))
            .ThenByDescending(g => g.IsLoved)
            .ThenByDescending(g => g.Quality)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCulture)
            .FirstOrDefault();

        var safeBest = storageGifts
            .Where(g => !g.IsCautioned)
            .OrderByDescending(g => g.IsLoved)
            .ThenByDescending(g => g.Quality)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCulture)
            .FirstOrDefault();

        return safeBest ?? topCautionedGift;
    }

    public static string FormatQualitySuffix(int quality) => quality switch
    {
        1 => "[银]",
        2 => "[金]",
        4 => "[铱]",
        _ => ""
    };

    public static bool ValidateExtractPreconditions(GiftMatchItem? gift, out string errorMessage)
    {
        if (gift is null)
        {
            errorMessage = "未找到可提取的礼物";
            return false;
        }

        if (gift.SourceChestRef is null || gift.SourceItemRef is null)
        {
            errorMessage = "箱子引用已失效，请重新打开手机再试";
            return false;
        }

        errorMessage = "";
        return true;
    }

    /// <summary>
    /// 判定多人联机下的提取权限（纯逻辑，支持单测）：
    /// - 单机 / 联机房主：允许全图提取；
    /// - 联机客机：仅允许提取当前所在地图的箱子，防止远端未同步地图卡死或丢物。
    /// </summary>
    public static bool CanExtractInMultiplayerMode(bool isMultiplayer, bool isMasterGame, bool isSameLocation, out string errorMessage)
    {
        if (isMultiplayer && !isMasterGame && !isSameLocation)
        {
            errorMessage = "联机客机仅支持提取同图箱子";
            return false;
        }

        errorMessage = "";
        return true;
    }

    /// <summary>
    /// 从原箱子原子提取 1 个礼物到玩家背包（若玩家当前空手且落入快捷栏则自动切到手持）。
    /// </summary>
    public static void TryExtractOneToInventory(GiftMatchItem gift, Action<bool, string> onCompleted)
    {
        if (!ValidateExtractPreconditions(gift, out string preErr))
        {
            onCompleted(false, preErr);
            return;
        }

        if (gift.SourceChestRef is not Chest chest || gift.SourceItemRef is not Item sourceItem)
        {
            onCompleted(false, "箱子引用已失效，请重试");
            return;
        }

        // 1. 单机模式：直接同步原子提取（无其他玩家，且菜单暂停时远端地图不轮询 NetMutex）
        if (!Game1.IsMultiplayer)
        {
            var (ok, msg) = ExecuteAtomicExtract(chest, sourceItem, gift);
            onCompleted(ok, msg);
            return;
        }

        // 2. 多人联机房主（权威端）：确认没被客机开着后直接同步权威扣减，自动经 NetField 同步全员
        var mutex = chest.GetMutex();
        if (Game1.IsMasterGame)
        {
            if (mutex.IsLocked())
            {
                onCompleted(false, "箱子正被队友占用");
                return;
            }

            var (ok, msg) = ExecuteAtomicExtract(chest, sourceItem, gift);
            onCompleted(ok, msg);
            return;
        }

        // 3. 多人联机客机：仅允许提取当前所在地图的箱子，通过 GetMutex()（兼容普通箱与祝尼魔箱全局锁）向房主申请锁后执行
        bool isSameLoc = gift.SourceLocationRef is GameLocation srcLoc
            && ReferenceEquals(srcLoc, Game1.currentLocation);
        if (!CanExtractInMultiplayerMode(true, false, isSameLoc, out string mpErr))
        {
            onCompleted(false, mpErr);
            return;
        }

        if (mutex.IsLocked())
        {
            onCompleted(false, "箱子正被队友占用");
            return;
        }

        mutex.RequestLock(
            acquired: () =>
            {
                (bool ok, string msg) res;
                try
                {
                    res = ExecuteAtomicExtract(chest, sourceItem, gift);
                }
                finally
                {
                    mutex.ReleaseLock();
                }

                onCompleted(res.ok, res.msg);
            },
            failed: () =>
            {
                onCompleted(false, "箱子正被队友占用");
            });
    }

    private static (bool ok, string message) ExecuteAtomicExtract(Chest chest, Item sourceItem, GiftMatchItem gift)
    {
        try
        {
            var items = chest.GetItemsForPlayer(Game1.player.UniqueMultiplayerID);
            int idx = items.IndexOf(sourceItem);
            if (idx < 0 || sourceItem.Stack <= 0)
                return (false, $"{gift.DisplayName} 已被取走");

            bool wasEmptyHanded = Game1.player.CurrentItem is null;
            Item one = sourceItem.getOne();
            one.Stack = 1;

            // 原子化：必须先确认成功放入背包，才扣减箱子里的原堆叠
            if (!Game1.player.addItemToInventoryBool(one))
                return (false, "背包已满，无法取出");

            sourceItem.Stack -= 1;
            if (sourceItem.Stack <= 0)
                items[idx] = null;
            items.RemoveEmptySlots();

            // 若玩家原本空手，尝试自动切到刚放进快捷栏的那一格，关手机即可直接递给 NPC
            if (wasEmptyHanded)
                TryFocusExtractedHotbarSlot(one.QualifiedItemId, gift.Quality);

            string qTag = FormatQualitySuffix(gift.Quality);
            string cautionNote = gift.IsCautioned ? $"({gift.CautionReason})" : "";
            return (true, $"已取出 {gift.DisplayName}{qTag}x1{cautionNote}");
        }
        catch
        {
            return (false, "提取异常，箱内未改动");
        }
    }

    private static void TryFocusExtractedHotbarSlot(string qualifiedItemId, int quality)
    {
        int maxHotbar = Math.Min(12, Game1.player.Items.Count);
        for (int i = 0; i < maxHotbar; i++)
        {
            Item? slotItem = Game1.player.Items[i];
            if (slotItem is null)
                continue;
            if (!string.Equals(slotItem.QualifiedItemId, qualifiedItemId, StringComparison.OrdinalIgnoreCase))
                continue;
            int slotQuality = slotItem is StardewValley.Object obj ? obj.Quality : 0;
            if (slotQuality == quality)
            {
                Game1.player.CurrentToolIndex = i;
                return;
            }
        }
    }

    /// <summary>
    /// 批量原子提取仓库中可交社区中心献祭或博物馆捐赠的物品到玩家背包：
    /// 严守“先入背包成功再扣原箱”，背包满立即停止且不丢物；联机房主全图权威扣减，客机仅提取同图箱子。
    /// </summary>
    public static void TryExtractBundleItems(
        IReadOnlyList<BundleExtractItem> bundleItems,
        Action<bool, string> onCompleted,
        string itemCategoryLabel = "献祭材料")
    {
        if (bundleItems is null || bundleItems.Count == 0)
        {
            onCompleted(false, $"仓库暂无可提取的{itemCategoryLabel}");
            return;
        }

        // 多人客机：安全过滤出同图箱子并顺序加锁提取
        if (Game1.IsMultiplayer && !Game1.IsMasterGame)
        {
            int skippedRemote = 0;
            var localEntries = new List<(BundleExtractItem Item, List<BundleChestStackRef> LocalStacks)>();
            foreach (var b in bundleItems)
            {
                var localStacks = b.ChestStacks
                    .Where(s => s.SourceLocationRef is GameLocation loc && ReferenceEquals(loc, Game1.currentLocation))
                    .ToList();
                if (localStacks.Count == 0)
                    skippedRemote++;
                else
                    localEntries.Add((b, localStacks));
            }

            if (localEntries.Count == 0)
            {
                onCompleted(false, "联机客机仅支持提取同图箱子");
                return;
            }

            int extracted = 0;
            int skippedFull = 0;
            int skippedLocked = 0;

            void ProcessNextFarmhand(int idx)
            {
                if (idx >= localEntries.Count)
                {
                    onCompleted(extracted > 0, FormatBatchExtractResult(extracted, skippedFull, skippedLocked, skippedRemote, itemCategoryLabel));
                    return;
                }

                var (bundleItem, stacks) = localEntries[idx];
                int remaining = bundleItem.StillNeedCount;
                ProcessFarmhandStack(stacks, 0, remaining, false, (itemExtracted, fullHit, lockHit) =>
                {
                    if (itemExtracted) extracted++;
                    if (fullHit) skippedFull++;
                    if (lockHit) skippedLocked++;
                    if (fullHit)
                    {
                        onCompleted(extracted > 0, FormatBatchExtractResult(extracted, skippedFull, skippedLocked, skippedRemote, itemCategoryLabel));
                        return;
                    }
                    ProcessNextFarmhand(idx + 1);
                });
            }

            ProcessNextFarmhand(0);
            return;
        }

        // 单机 / 联机房主：同步权威批量原子提取
        int okCount = 0;
        int fullCount = 0;
        int lockCount = 0;

        foreach (var bundleItem in bundleItems)
        {
            int remaining = bundleItem.StillNeedCount;
            if (remaining <= 0)
                continue;

            bool gotAnyForThisItem = false;
            bool hitFull = false;

            foreach (var stackRef in bundleItem.ChestStacks)
            {
                if (remaining <= 0)
                    break;
                if (stackRef.SourceChestRef is not Chest chest || stackRef.SourceItemRef is not Item sourceItem)
                    continue;
                if (Game1.IsMultiplayer && chest.GetMutex().IsLocked())
                {
                    lockCount++;
                    continue;
                }

                int taken = ExecuteAtomicStackExtract(chest, sourceItem, remaining, out bool backpackFull);
                if (taken > 0)
                {
                    remaining -= taken;
                    gotAnyForThisItem = true;
                }
                if (backpackFull)
                {
                    hitFull = true;
                    break;
                }
            }

            if (gotAnyForThisItem)
                okCount++;
            if (hitFull)
            {
                fullCount++;
                break;
            }
        }

        onCompleted(okCount > 0, FormatBatchExtractResult(okCount, fullCount, lockCount, 0, itemCategoryLabel));
    }

    private static void ProcessFarmhandStack(
        List<BundleChestStackRef> stacks,
        int stackIdx,
        int remaining,
        bool gotAny,
        Action<bool, bool, bool> done)
    {
        if (remaining <= 0 || stackIdx >= stacks.Count)
        {
            done(gotAny, false, false);
            return;
        }

        var stackRef = stacks[stackIdx];
        if (stackRef.SourceChestRef is not Chest chest || stackRef.SourceItemRef is not Item sourceItem)
        {
            ProcessFarmhandStack(stacks, stackIdx + 1, remaining, gotAny, done);
            return;
        }

        var mutex = chest.GetMutex();
        if (mutex.IsLocked())
        {
            done(gotAny, false, true);
            return;
        }

        mutex.RequestLock(
            acquired: () =>
            {
                int taken = 0;
                bool full = false;
                try
                {
                    taken = ExecuteAtomicStackExtract(chest, sourceItem, remaining, out full);
                }
                finally
                {
                    mutex.ReleaseLock();
                }

                if (full)
                {
                    done(gotAny || taken > 0, true, false);
                    return;
                }

                ProcessFarmhandStack(stacks, stackIdx + 1, remaining - taken, gotAny || taken > 0, done);
            },
            failed: () => done(gotAny, false, true));
    }

    /// <summary>
    /// 计算 addItemToInventory 后的真实入包数量（防止背包无空位但存在接近 999 堆叠时部分放入导致漏扣原箱/刷物）。
    /// </summary>
    public static int ComputeActuallyAddedCount(int requestedTake, int remainingStackAfterAdd)
    {
        if (requestedTake <= 0)
            return 0;
        int rem = Math.Clamp(remainingStackAfterAdd, 0, requestedTake);
        return requestedTake - rem;
    }

    private static int ExecuteAtomicStackExtract(Chest chest, Item sourceItem, int maxTake, out bool backpackFull)
    {
        backpackFull = false;
        if (maxTake <= 0)
            return 0;

        try
        {
            var items = chest.GetItemsForPlayer(Game1.player.UniqueMultiplayerID);
            int idx = items.IndexOf(sourceItem);
            if (idx < 0 || sourceItem.Stack <= 0)
                return 0;

            int take = Math.Min(maxTake, sourceItem.Stack);
            Item extracted = sourceItem.getOne();
            extracted.Stack = take;

            Item? remaining = Game1.player.addItemToInventory(extracted);
            int actuallyAdded = ComputeActuallyAddedCount(take, remaining?.Stack ?? 0);
            if (actuallyAdded <= 0)
            {
                backpackFull = true;
                return 0;
            }

            sourceItem.Stack -= actuallyAdded;
            if (sourceItem.Stack <= 0)
                items[idx] = null;
            items.RemoveEmptySlots();

            if (actuallyAdded < take)
                backpackFull = true;
            return actuallyAdded;
        }
        catch
        {
            return 0;
        }
    }

    public static string FormatBatchExtractResult(
        int extracted,
        int skippedFull,
        int skippedLocked,
        int skippedRemote,
        string itemCategoryLabel = "献祭材料")
    {
        string label = string.IsNullOrWhiteSpace(itemCategoryLabel) ? "物品" : itemCategoryLabel.Trim();
        if (extracted <= 0)
        {
            if (skippedFull > 0) return $"背包已满，无法提取{label}";
            if (skippedLocked > 0) return "箱子正被队友占用";
            if (skippedRemote > 0) return "联机客机仅支持提取同图箱子";
            return $"未提取到{label}";
        }

        var notes = new List<string>();
        if (skippedFull > 0) notes.Add("背包已满");
        if (skippedLocked > 0) notes.Add("部分被队友占用");
        if (skippedRemote > 0) notes.Add($"跳过远端{skippedRemote}项");

        return notes.Count == 0
            ? $"已提取 {extracted} 项{label}到背包"
            : $"已提取 {extracted} 项({string.Join("，", notes)})";
    }
}
