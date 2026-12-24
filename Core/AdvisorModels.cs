namespace PocketJunimo.Core;

public sealed class DayContextSnapshot
{
    public int Year { get; set; } = 1;
    public string Season { get; set; } = "spring";
    public int DayOfMonth { get; set; } = 1;
    public int TimeOfDay { get; set; } = 600;
    public bool IsRaining { get; set; }
    public bool IsLightning { get; set; }
    public bool IsSnowing { get; set; }
    public bool IsGreenRainToday { get; set; }
    public bool IsGreenRainTomorrow { get; set; }
    /// <summary>明日天气预报是否为雨天/雷雨/绿雨（用于触发「今日浇完水送水壶升级」黄金窗口）。</summary>
    public bool IsRainingTomorrow { get; set; }
    public double DailyLuck { get; set; }
    public bool IsFestivalToday { get; set; }
    public string FestivalName { get; set; } = "";
    public bool IsBooksellerToday { get; set; }
    public bool IsTravelingCartToday { get; set; }
    public int Money { get; set; }
    public int Stamina { get; set; }
    public int MaxStamina { get; set; } = 270;
    public int FreeInventorySlots { get; set; }
    /// <summary>玩家背包总容量（12 / 24 / 36；默认 36 以避免测试桩误触发扩包提示）。</summary>
    public int MaxInventorySlots { get; set; } = 36;
    /// <summary>矿井历史最深层数（-1 表示未采集，0~120+ 为真实层数）。</summary>
    public int DeepestMineLevel { get; set; } = -1;
    /// <summary>耕种技能等级（-1 表示未采集，6 级解锁优质洒水器）。</summary>
    public int FarmingLevel { get; set; } = -1;
    /// <summary>水壶升级等级（-1 未知，0 普通 / 1 铜 / 2 钢 / 3 金 / 4 铱）。</summary>
    public int WateringCanUpgradeLevel { get; set; } = -1;
    /// <summary>镐子升级等级（-1 未知，0~4）。</summary>
    public int PickaxeUpgradeLevel { get; set; } = -1;
    /// <summary>斧头升级等级（-1 未知，0~4，2=钢斧可进秘密森林）。</summary>
    public int AxeUpgradeLevel { get; set; } = -1;
    /// <summary>当前是否有工具正在克林特铁匠铺升级中。</summary>
    public bool IsToolBeingUpgraded { get; set; }
    /// <summary>农场当前已摆放的洒水器数量（-1 表示未采集）。</summary>
    public int FarmSprinklerCount { get; set; } = -1;
    /// <summary>农场最高级鸡舍等级（-1 未知，0 无，1 普通鸡舍，2 大鸡舍，3 豪华鸡舍）。</summary>
    public int HighestCoopTier { get; set; } = -1;
    /// <summary>农场最高级畜棚等级（-1 未知，0 无，1 普通畜棚，2 大畜棚，3 豪华畜棚）。</summary>
    public int HighestBarnTier { get; set; } = -1;
    public string CurrentLocationInternalName { get; set; } = "Farm";
    public string CurrentLocationName { get; set; } = "农场";
    public bool HasHorse { get; set; }
    public bool IsJojaRoute { get; set; }
    public bool HasMinecartsUnlocked { get; set; }
    public bool HasGreenhouseUnlocked { get; set; }
    public bool HasBusUnlocked { get; set; }
    public bool IsCommunityCenterComplete { get; set; }
    public bool HasIslandUnlocked { get; set; }
    /// <summary>农场当前鸡舍与畜棚内的动物总数（用于秋季/冬季干草储粮精准预警）。</summary>
    public int FarmAnimalCount { get; set; }
    /// <summary>筒仓当前存储的干草数。</summary>
    public int HayInSilos { get; set; }
    /// <summary>所有筒仓的总干草容量（0 表示尚未建造筒仓）。</summary>
    public int HayCapacity { get; set; }
    /// <summary>背包与仓库箱子中额外囤积的干草数（物品 ID 178）。</summary>
    public int HayInStorage { get; set; }
    /// <summary>锅炉房未完成收集包摘要（如 "铁匠收集包(还差1格)"）。</summary>
    public List<string> UncompletedBoilerBundles { get; set; } = new();
    /// <summary>茶水间未完成收集包摘要（如 "夏季作物收集包(还差2格)"）。</summary>
    public List<string> UncompletedPantryBundles { get; set; } = new();
    public HashSet<string> MissingBundleItemIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>玩家背包与全图箱子中已持有的物品裸 ID 集合（避免推荐重复去钓/采集已有献祭物，如箱子里已有木跃鱼）。</summary>
    public HashSet<string> OwnedItemIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>社区中心当前未完成收集包中、已存于仓库且可立即提取交付的材料列表。</summary>
    public List<BundleExtractItem> ReadyBundleItems { get; set; } = new();
    /// <summary>博物馆尚未捐赠、已存于仓库且背包中尚未携带的可捐藏品列表。</summary>
    public List<BundleExtractItem> ReadyMuseumItems { get; set; } = new();
    /// <summary>未来 7 天内即将到来的本季节点摘要（如 "4天后: 夏威夷宴会"）。</summary>
    public List<string> UpcomingMilestoneNotes { get; set; } = new();

    public int DaysLeftInSeason => Math.Max(0, 28 - DayOfMonth);
}

public sealed class ProgressiveTip
{
    public string Id { get; set; } = "";
    public string Tag { get; set; } = "提示";
    public string Title { get; set; } = "";
    public string Level1 { get; set; } = "";
    public string Level2 { get; set; } = "";
    public string Level3 { get; set; } = "";
    public int Priority { get; set; }
    public bool IsSpecialAlert { get; set; }
}

public sealed class StorageHit
{
    public string LocationLabel { get; set; } = "";
    public int Count { get; set; }
}

public sealed class BundleChestStackRef
{
    public string SourceLabel { get; set; } = "";
    public int Stack { get; set; }
    public int Quality { get; set; }
    public object? SourceChestRef { get; set; }
    public object? SourceLocationRef { get; set; }
    public object? SourceItemRef { get; set; }
}

public sealed class BundleExtractItem
{
    public string AreaName { get; set; } = "";
    public string BundleName { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int RequiredCount { get; set; } = 1;
    public int InBackpackCount { get; set; }
    public int StillNeedCount => Math.Max(0, RequiredCount - InBackpackCount);
    public int MinQuality { get; set; }
    public string SourceLabel { get; set; } = "";
    public List<BundleChestStackRef> ChestStacks { get; set; } = new();
}

public sealed class QuestAdvice
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsPinned { get; set; }
    public string TargetNpcInternalName { get; set; } = "";
    public string TargetNpcDisplayName { get; set; } = "";
    public string TargetItemId { get; set; } = "";
    public string TargetItemName { get; set; } = "";
    public int RequiredCount { get; set; }
    public int BackpackCount { get; set; }
    public List<StorageHit> ChestHits { get; set; } = new();
    public bool NeededForBundle { get; set; }
    public string NpcAreaLevel1 { get; set; } = "";
    public string NpcScheduleLevel2 { get; set; } = "";
    public string HintLevel1 { get; set; } = "";
    public string HintLevel2 { get; set; } = "";
    public string HintLevel3 { get; set; } = "";

    public int TotalOwned => BackpackCount + ChestHits.Sum(h => h.Count);

    /// <summary>实际拥有的有效渐进层数（避免无增量内容时让玩家空点 3 次）。</summary>
    public int MaxRevealLevel
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(HintLevel3))
                return 3;
            if (!string.IsNullOrWhiteSpace(HintLevel2) || !string.IsNullOrWhiteSpace(NpcScheduleLevel2))
                return 2;
            return 1;
        }
    }
}

public sealed class GiftMatchItem
{
    public string ItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsLoved { get; set; }
    public string SourceLabel { get; set; } = "";
    public int Count { get; set; }
    /// <summary>物品星级品质（0=普通，1=银星，2=金星，4=铱星）。</summary>
    public int Quality { get; set; }
    /// <summary>惜售/冲突提醒（如：献祭缺 / 未捐博物馆 / 技能书 / 任务用 / 稀有贵重 / 贵重独苗）。为空表示可放心日常送。</summary>
    public string CautionReason { get; set; } = "";
    /// <summary>仅用于当次界面快照内一键提取的源箱子、源位置与源物品引用（不参与序列化）。</summary>
    public object? SourceChestRef { get; set; }
    public object? SourceLocationRef { get; set; }
    public object? SourceItemRef { get; set; }

    public bool IsCautioned => !string.IsNullOrEmpty(CautionReason);
}

public sealed class NpcProfile
{
    public string InternalName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsTracked { get; set; }
    public int FriendshipHearts { get; set; }
    public bool IsBirthdayToday { get; set; }
    /// <summary>距下次生日天数（0=今日生日，1~7=近期生日，-1=未设置或无需关注）。</summary>
    public int DaysUntilBirthday { get; set; } = -1;
    public bool CanGiftToday { get; set; } = true;
    /// <summary>今天是否已经和该 NPC 聊过天（每天 +20 好感，避免漏聊）。</summary>
    public bool TalkedToToday { get; set; }
    /// <summary>今天是否已经送过礼。</summary>
    public bool GiftedToday { get; set; }
    /// <summary>本周已送礼次数（0~2，每周日重置）。</summary>
    public int GiftsThisWeek { get; set; }
    public string CurrentLocationInternalName { get; set; } = "";
    public string CurrentLocationName { get; set; } = "";
    /// <summary>玩家当前走到该 NPC 所在位置是否能进门见到 TA。</summary>
    public bool CanMeetNow { get; set; } = true;
    /// <summary>当前门禁/好感拦截原因（如：需≥2心且10:00开门 / 09:00开门 / 周三休店）。</summary>
    public string AccessBlockReason { get; set; } = "";
    /// <summary>当前不可进时，最早可接触的时间与地点提示（如：12:00去煤矿森林可遇）。</summary>
    public string EarliestMeetHint { get; set; } = "";
    /// <summary>今天剩余时间内是否完全无法接触（例如雨天待在未满2心的独居小屋里）。</summary>
    public bool IsUnreachableToday { get; set; }
    public string NextScheduleWindow { get; set; } = "";
    public string ScheduleSummaryLevel1 { get; set; } = "";
    public string ScheduleDetailLevel2 { get; set; } = "";
    public List<GiftMatchItem> BackpackGifts { get; set; } = new();
    public List<GiftMatchItem> StorageGifts { get; set; } = new();
    public List<string> UnownedLovedGifts { get; set; } = new();
    public List<string> UnownedLikedGifts { get; set; } = new();

    public bool HasOwnedLovedGift =>
        BackpackGifts.Any(g => g.IsLoved) || StorageGifts.Any(g => g.IsLoved);

    public bool HasSafeOwnedGift =>
        BackpackGifts.Any(g => !g.IsCautioned) || StorageGifts.Any(g => !g.IsCautioned);
}
