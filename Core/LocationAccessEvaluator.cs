namespace PocketJunimo.Core;

/// <summary>
/// 玩家当前的场景解锁进度快照（用于判断门禁与特殊区域准入）。
/// </summary>
public sealed class WorldUnlockFlags
{
    public bool HasTownKey { get; init; }
    public bool IsCommunityCenterComplete { get; init; }
    public bool HasRustyKey { get; init; }
    public bool HasBusUnlocked { get; init; }
    public bool HasIslandUnlocked { get; init; }
    /// <summary>今日若为封锁会场型节日，记录被封锁的室外会场内部名（Town / Beach / Forest）。</summary>
    public string? FestivalLockedVenue { get; init; }
    /// <summary>今日节日的开放时间（如万灵节 2200）；开放前该会场及其依赖通行入口均不可进入。</summary>
    public int FestivalStartTime { get; init; }
}

public sealed record ScheduleStop(
    int TimeOfDay,
    string LocationInternalName,
    string LocationDisplayName,
    bool IsInLockedBedroom = false);

public sealed record LocationAccessResult(bool CanEnter, string BlockReason, int OpensAtTime = 0);

public sealed record NpcMeetabilityResult(
    bool CanMeetNow,
    string BlockReason,
    string EarliestMeetHint,
    bool IsUnreachableToday);

/// <summary>
/// 星露谷 1.6 场景门禁、营业时间与 NPC 好感门槛判定器（纯逻辑，零依赖，支持完整单元测试）。
/// </summary>
public static class LocationAccessEvaluator
{
    public static LocationAccessResult EvaluateLocationAccess(
        string? locationInternalName,
        int timeOfDay,
        int dayOfMonth,
        bool isRaining,
        int npcFriendshipHearts,
        WorldUnlockFlags? unlocks = null)
    {
        if (string.IsNullOrWhiteSpace(locationInternalName))
            return new LocationAccessResult(true, "");

        unlocks ??= new WorldUnlockFlags();
        string loc = locationInternalName.Trim();
        int dow = dayOfMonth % 7; // 1=周一, 2=周二, 3=周三, 4=周四, 5=周五, 6=周六, 0=周日

        // 0. 节日会场封锁：节日开放前会场处于“正在布置中”无法进入（如万灵节 22:00 前无法进入镇广场及镇上建筑）
        if (!string.IsNullOrWhiteSpace(unlocks.FestivalLockedVenue) &&
            unlocks.FestivalStartTime > 0 &&
            timeOfDay < unlocks.FestivalStartTime &&
            IsLocationBlockedByFestivalVenue(loc, unlocks.FestivalLockedVenue))
        {
            string openStr = AdvisorRuleEngine.FormatTime(unlocks.FestivalStartTime);
            return new LocationAccessResult(false, $"节日布置中({openStr}后开放)");
        }

        // 1. 特殊进度解锁区域
        if (loc.Equals("Sewer", StringComparison.OrdinalIgnoreCase) && !unlocks.HasRustyKey)
            return new LocationAccessResult(false, "未解锁下水道(需生锈钥匙)");

        if ((loc.Equals("Desert", StringComparison.OrdinalIgnoreCase) ||
             loc.Equals("SandyHouse", StringComparison.OrdinalIgnoreCase) ||
             loc.Equals("SkullCave", StringComparison.OrdinalIgnoreCase)) && !unlocks.HasBusUnlocked)
            return new LocationAccessResult(false, "未解锁沙漠(需修巴士)");

        if (loc.StartsWith("Island", StringComparison.OrdinalIgnoreCase) && !unlocks.HasIslandUnlocked)
            return new LocationAccessResult(false, "未解锁姜岛");

        // 2. 单身独居小屋：原版 1.6 必须 ≥2 心才能开门进入，且 10:00 才开门（持有小镇钥匙可豁免时间）
        if (loc.Equals("LeahHouse", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("ElliottHouse", StringComparison.OrdinalIgnoreCase))
        {
            bool needsHearts = npcFriendshipHearts < 2;
            bool closedByTime = !unlocks.HasTownKey && (timeOfDay < 1000 || timeOfDay >= 1800);
            if (needsHearts && timeOfDay < 1000)
                return new LocationAccessResult(false, "需≥2心且10:00开门", 1000);
            if (needsHearts)
                return new LocationAccessResult(false, "需≥2心才能进屋");
            if (closedByTime)
                return new LocationAccessResult(false, timeOfDay < 1000 ? "10:00开门" : "已关门(18:00)", timeOfDay < 1000 ? 1000 : 0);
            return new LocationAccessResult(true, "");
        }

        // 独立卧室映射（如塞巴斯蒂安房间）
        if (loc.Equals("SebastianRoom", StringComparison.OrdinalIgnoreCase) && npcFriendshipHearts < 2)
            return new LocationAccessResult(false, "需≥2心才能进卧室");

        // 小镇钥匙豁免普通居民家/商铺的营业时间门禁
        if (unlocks.HasTownKey)
            return new LocationAccessResult(true, "");

        // 3. 商铺与居民家营业/开门时间
        if (loc.Equals("SeedShop", StringComparison.OrdinalIgnoreCase))
        {
            if (dow == 3 && !unlocks.IsCommunityCenterComplete)
                return new LocationAccessResult(false, "周三休店");
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 2100)
                return new LocationAccessResult(false, "已打烊(21:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("FishShop", StringComparison.OrdinalIgnoreCase))
        {
            if (dow == 6 && !isRaining)
                return new LocationAccessResult(false, "周六晴天休店");
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 1700)
                return new LocationAccessResult(false, "已打烊(17:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("Saloon", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 1200)
                return new LocationAccessResult(false, "12:00开门", 1200);
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("Blacksmith", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 1600)
                return new LocationAccessResult(false, "已打烊(16:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("Hospital", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 1500)
                return new LocationAccessResult(false, "已关门(15:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("AnimalShop", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 1800)
                return new LocationAccessResult(false, "已关门(18:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("ArchaeologyHouse", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 800)
                return new LocationAccessResult(false, "08:00开门", 800);
            if (timeOfDay >= 1800)
                return new LocationAccessResult(false, "已关门(18:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("ScienceHouse", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("Trailer", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("Trailer_Big", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("JoshHouse", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("HaleyHouse", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("SamHouse", StringComparison.OrdinalIgnoreCase) ||
            loc.Equals("ManorHouse", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 2000)
                return new LocationAccessResult(false, "已关门(20:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("JojaMart", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay < 900)
                return new LocationAccessResult(false, "09:00开门", 900);
            if (timeOfDay >= 2300)
                return new LocationAccessResult(false, "已打烊(23:00)");
            return new LocationAccessResult(true, "");
        }

        if (loc.Equals("WizardHouse", StringComparison.OrdinalIgnoreCase))
        {
            if (timeOfDay >= 2300)
                return new LocationAccessResult(false, "已关门(23:00)");
            return new LocationAccessResult(true, "");
        }

        // 其余室外区域（Town/Forest/Mountain/Beach/Tent 等）默认随时可进
        return new LocationAccessResult(true, "");
    }

    private static readonly HashSet<string> TownDependentInteriorMaps = new(StringComparer.OrdinalIgnoreCase)
    {
        "SeedShop",
        "Saloon",
        "Blacksmith",
        "Hospital",
        "ArchaeologyHouse",
        "JojaMart",
        "Trailer",
        "Trailer_Big",
        "JoshHouse",
        "HaleyHouse",
        "SamHouse",
        "ManorHouse",
        "CommunityCenter",
        "HarveyRoom"
    };

    private static bool IsLocationBlockedByFestivalVenue(string loc, string festivalVenue)
    {
        if (loc.Equals(festivalVenue, StringComparison.OrdinalIgnoreCase))
            return true;

        if (festivalVenue.Equals("Town", StringComparison.OrdinalIgnoreCase) && TownDependentInteriorMaps.Contains(loc))
            return true;

        if (festivalVenue.Equals("Beach", StringComparison.OrdinalIgnoreCase) &&
            (loc.Equals("FishShop", StringComparison.OrdinalIgnoreCase) || loc.Equals("ElliottHouse", StringComparison.OrdinalIgnoreCase)))
            return true;

        if (festivalVenue.Equals("Forest", StringComparison.OrdinalIgnoreCase) &&
            (loc.Equals("AnimalShop", StringComparison.OrdinalIgnoreCase) || loc.Equals("LeahHouse", StringComparison.OrdinalIgnoreCase) || loc.Equals("WizardHouse", StringComparison.OrdinalIgnoreCase)))
            return true;

        return false;
    }

    /// <summary>
    /// 包含独立 NPC 卧室门的室内地图（未满 2 心即使进了大门，在 NPC 离开卧室前也无法进入其房间）。
    /// </summary>
    private static readonly HashSet<string> IndoorMapsWithLockedBedrooms = new(StringComparer.OrdinalIgnoreCase)
    {
        "SeedShop",
        "ScienceHouse",
        "HaleyHouse",
        "SamHouse",
        "AnimalShop",
        "JoshHouse",
        "ManorHouse",
        "Hospital",
        "Trailer_Big",
        "Blacksmith"
    };

    /// <summary>
    /// 综合当前场景门禁、同地图卧室门禁（未满2心在首次离开卧室前不可进）与后续日程，
    /// 计算玩家现在能否见到该 NPC，以及最早可接触的时间窗。
    /// </summary>
    public static NpcMeetabilityResult EvaluateNpcMeetability(
        string? currentLocationInternalName,
        int currentTimeOfDay,
        int dayOfMonth,
        bool isRaining,
        int npcFriendshipHearts,
        IReadOnlyList<ScheduleStop> upcomingStops,
        WorldUnlockFlags? unlocks = null,
        string? npcDefaultMap = null,
        int? firstScheduleTimeToday = null,
        bool isSleeping = false,
        bool isCurrentlyInLockedBedroom = false,
        string? lockedBedroomLabel = null)
    {
        var nowAccess = EvaluateLocationAccess(
            currentLocationInternalName,
            currentTimeOfDay,
            dayOfMonth,
            isRaining,
            npcFriendshipHearts,
            unlocks);

        // 0. 同地图卧室门禁：
        //    a) 差分 BFS 精确检测到 NPC 当前就在未满2心的锁门卧室内（如阿比盖尔在自己或皮埃尔卧室）
        //    b) 或 NPC 正在睡觉 / 尚未到今天第一次日程移动时间（兜底单测或无地图数据场景）
        bool blockedInBedroom = isCurrentlyInLockedBedroom;
        if (!blockedInBedroom &&
            nowAccess.CanEnter &&
            npcFriendshipHearts < 2 &&
            !string.IsNullOrWhiteSpace(currentLocationInternalName) &&
            IndoorMapsWithLockedBedrooms.Contains(currentLocationInternalName) &&
            string.Equals(currentLocationInternalName, npcDefaultMap, StringComparison.OrdinalIgnoreCase))
        {
            if (isSleeping)
                blockedInBedroom = true;
            else if (firstScheduleTimeToday.HasValue && currentTimeOfDay < firstScheduleTimeToday.Value)
                blockedInBedroom = true;
        }

        if (blockedInBedroom)
        {
            string roomName = string.IsNullOrWhiteSpace(lockedBedroomLabel) ? "卧室" : lockedBedroomLabel.Trim();
            string blockedReason = $"未满2心进不了{roomName}";

            if (isSleeping)
                return new NpcMeetabilityResult(false, $"已回{roomName}休息(需≥2心)", "今日已休息，明天再送", true);

            // 顺着后续日程跳过同样还在卧室里的移动（如 09:00 卧室床->卧室电脑），找到第一个出卧室且建筑开门的节点
            int minTime = !isCurrentlyInLockedBedroom && firstScheduleTimeToday.HasValue
                ? Math.Max(currentTimeOfDay, firstScheduleTimeToday.Value)
                : currentTimeOfDay;

            foreach (var stop in upcomingStops.Where(s => s.TimeOfDay >= minTime && !s.IsInLockedBedroom).OrderBy(s => s.TimeOfDay))
            {
                var stopAccess = EvaluateLocationAccess(
                    stop.LocationInternalName,
                    stop.TimeOfDay,
                    dayOfMonth,
                    isRaining,
                    npcFriendshipHearts,
                    unlocks);
                if (stopAccess.CanEnter)
                {
                    bool sameMapHall = string.Equals(stop.LocationInternalName, currentLocationInternalName, StringComparison.OrdinalIgnoreCase);
                    string hint = sameMapHall
                        ? $"{AdvisorRuleEngine.FormatTime(stop.TimeOfDay)}出卧室在{stop.LocationDisplayName}可遇"
                        : $"{AdvisorRuleEngine.FormatTime(stop.TimeOfDay)}去{stop.LocationDisplayName}可遇";
                    return new NpcMeetabilityResult(false, blockedReason, hint, false);
                }
            }

            if (!isCurrentlyInLockedBedroom && firstScheduleTimeToday.HasValue && currentTimeOfDay < firstScheduleTimeToday.Value)
            {
                return new NpcMeetabilityResult(
                    false,
                    blockedReason,
                    $"{AdvisorRuleEngine.FormatTime(firstScheduleTimeToday.Value)}出卧室后可遇",
                    false);
            }

            return new NpcMeetabilityResult(false, blockedReason, "今日不出卧室，暂无法见面", true);
        }

        if (nowAccess.CanEnter)
            return new NpcMeetabilityResult(true, "", "", false);

        // 情况 A：只是当前建筑还没到开门时间（如 08:30 在居民家，09:00 开门），且好感足够或开门时已出卧室
        if (nowAccess.OpensAtTime > currentTimeOfDay)
        {
            var openCheck = EvaluateLocationAccess(
                currentLocationInternalName,
                nowAccess.OpensAtTime,
                dayOfMonth,
                isRaining,
                npcFriendshipHearts,
                unlocks);
            if (openCheck.CanEnter)
            {
                bool hasLockedStopAtOrBeforeOpen = upcomingStops.Any(s => s.IsInLockedBedroom && s.TimeOfDay <= nowAccess.OpensAtTime);
                bool stillInBedroomAtOpen = hasLockedStopAtOrBeforeOpen || (
                    npcFriendshipHearts < 2 &&
                    !string.IsNullOrWhiteSpace(currentLocationInternalName) &&
                    IndoorMapsWithLockedBedrooms.Contains(currentLocationInternalName) &&
                    string.Equals(currentLocationInternalName, npcDefaultMap, StringComparison.OrdinalIgnoreCase) &&
                    firstScheduleTimeToday.HasValue &&
                    nowAccess.OpensAtTime < firstScheduleTimeToday.Value);

                if (!stillInBedroomAtOpen)
                {
                    var earlierStop = upcomingStops
                        .Where(s => s.TimeOfDay >= currentTimeOfDay && s.TimeOfDay < nowAccess.OpensAtTime && !s.IsInLockedBedroom)
                        .OrderBy(s => s.TimeOfDay)
                        .FirstOrDefault(s => EvaluateLocationAccess(s.LocationInternalName, s.TimeOfDay, dayOfMonth, isRaining, npcFriendshipHearts, unlocks).CanEnter);

                    if (earlierStop is not null)
                    {
                        return new NpcMeetabilityResult(
                            false,
                            nowAccess.BlockReason,
                            $"{AdvisorRuleEngine.FormatTime(earlierStop.TimeOfDay)}去{earlierStop.LocationDisplayName}可遇",
                            false);
                    }

                    return new NpcMeetabilityResult(
                        false,
                        nowAccess.BlockReason,
                        $"{AdvisorRuleEngine.FormatTime(nowAccess.OpensAtTime)}开门后可见",
                        false);
                }
            }
        }

        // 情况 B：当前门锁/休店/好感不足，顺着后续日程跳过卧室节点，找第一个玩家能进入的公共地点
        int minMeetTime = (npcFriendshipHearts < 2 && firstScheduleTimeToday.HasValue &&
                           !string.IsNullOrWhiteSpace(currentLocationInternalName) &&
                           IndoorMapsWithLockedBedrooms.Contains(currentLocationInternalName) &&
                           string.Equals(currentLocationInternalName, npcDefaultMap, StringComparison.OrdinalIgnoreCase))
            ? Math.Max(currentTimeOfDay, firstScheduleTimeToday.Value)
            : currentTimeOfDay;

        foreach (var stop in upcomingStops.Where(s => s.TimeOfDay >= minMeetTime && !s.IsInLockedBedroom).OrderBy(s => s.TimeOfDay))
        {
            var stopAccess = EvaluateLocationAccess(
                stop.LocationInternalName,
                stop.TimeOfDay,
                dayOfMonth,
                isRaining,
                npcFriendshipHearts,
                unlocks);

            if (stopAccess.CanEnter)
            {
                bool sameMapHall = string.Equals(stop.LocationInternalName, currentLocationInternalName, StringComparison.OrdinalIgnoreCase);
                string hint = sameMapHall
                    ? $"{AdvisorRuleEngine.FormatTime(stop.TimeOfDay)}出卧室在{stop.LocationDisplayName}可遇"
                    : $"{AdvisorRuleEngine.FormatTime(stop.TimeOfDay)}去{stop.LocationDisplayName}可遇";
                return new NpcMeetabilityResult(false, nowAccess.BlockReason, hint, false);
            }
        }

        return new NpcMeetabilityResult(false, nowAccess.BlockReason, "今日不出门，暂无法见面", true);
    }
}
