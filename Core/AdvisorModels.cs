namespace PelicanPocket.Core;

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
    public double DailyLuck { get; set; }
    public bool IsFestivalToday { get; set; }
    public string FestivalName { get; set; } = "";
    public bool IsBooksellerToday { get; set; }
    public bool IsTravelingCartToday { get; set; }
    public int Money { get; set; }
    public int Stamina { get; set; }
    public int MaxStamina { get; set; } = 270;
    public int FreeInventorySlots { get; set; }
    public string CurrentLocationInternalName { get; set; } = "Farm";
    public string CurrentLocationName { get; set; } = "农场";
    public bool HasHorse { get; set; }
    public HashSet<string> MissingBundleItemIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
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
}

public sealed class NpcProfile
{
    public string InternalName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsTracked { get; set; }
    public int FriendshipHearts { get; set; }
    public bool IsBirthdayToday { get; set; }
    public bool CanGiftToday { get; set; } = true;
    public string CurrentLocationInternalName { get; set; } = "";
    public string CurrentLocationName { get; set; } = "";
    public string NextScheduleWindow { get; set; } = "";
    public string ScheduleSummaryLevel1 { get; set; } = "";
    public string ScheduleDetailLevel2 { get; set; } = "";
    public List<GiftMatchItem> BackpackGifts { get; set; } = new();
    public List<GiftMatchItem> StorageGifts { get; set; } = new();
    public List<string> UnownedLovedGifts { get; set; } = new();
    public List<string> UnownedLikedGifts { get; set; } = new();

    public bool HasOwnedLovedGift =>
        BackpackGifts.Any(g => g.IsLoved) || StorageGifts.Any(g => g.IsLoved);
}
