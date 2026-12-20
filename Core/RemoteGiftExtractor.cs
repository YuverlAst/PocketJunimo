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
    /// 从仓库可送礼列表中挑选最适合一键提取的 1 件日常礼物：
    /// 严禁选取任何标有惜售/冲突原因的物品；安全品按「最爱 > 喜欢」「铱>金>银>普通」排序。
    /// </summary>
    public static GiftMatchItem? SelectBestExtractableGift(
        IReadOnlyList<GiftMatchItem> storageGifts,
        out GiftMatchItem? blockedCautionedGift)
    {
        blockedCautionedGift = storageGifts
            .Where(g => g.IsCautioned)
            .OrderByDescending(g => g.IsLoved)
            .ThenByDescending(g => g.Quality)
            .FirstOrDefault();

        return storageGifts
            .Where(g => !g.IsCautioned)
            .OrderByDescending(g => g.IsLoved)
            .ThenByDescending(g => g.Quality)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCulture)
            .FirstOrDefault();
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

        if (gift.IsCautioned)
        {
            errorMessage = $"已拦截慎送品：{gift.DisplayName}（{gift.CautionReason}）";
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

        // 单机模式没有其他玩家，且打开手机菜单时远端地图暂停、不会轮询 NetMutex；直接同步原子提取即可
        if (!Game1.IsMultiplayer)
        {
            var (ok, msg) = ExecuteAtomicExtract(chest, sourceItem, gift);
            onCompleted(ok, msg);
            return;
        }

        if (chest.mutex.IsLocked())
        {
            onCompleted(false, "箱子正被队友占用");
            return;
        }

        chest.mutex.RequestLock(
            acquired: () =>
            {
                (bool ok, string msg) res;
                try
                {
                    res = ExecuteAtomicExtract(chest, sourceItem, gift);
                }
                finally
                {
                    chest.mutex.ReleaseLock();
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
            chest.clearNulls();

            // 若玩家原本空手，尝试自动切到刚放进快捷栏的那一格，关手机即可直接递给 NPC
            if (wasEmptyHanded)
                TryFocusExtractedHotbarSlot(one.QualifiedItemId, gift.Quality);

            string qTag = FormatQualitySuffix(gift.Quality);
            return (true, $"已取出 {gift.DisplayName}{qTag}x1");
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
}
