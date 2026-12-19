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
}

public sealed record ScheduleStop(int TimeOfDay, string LocationInternalName, string LocationDisplayName);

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

    /// <summary>
    /// 综合当前场景门禁与后续日程，计算玩家现在能否见到该 NPC，以及最早可接触的时间窗。
    /// </summary>
    public static NpcMeetabilityResult EvaluateNpcMeetability(
        string? currentLocationInternalName,
        int currentTimeOfDay,
        int dayOfMonth,
        bool isRaining,
        int npcFriendshipHearts,
        IReadOnlyList<ScheduleStop> upcomingStops,
        WorldUnlockFlags? unlocks = null)
    {
        var nowAccess = EvaluateLocationAccess(
            currentLocationInternalName,
            currentTimeOfDay,
            dayOfMonth,
            isRaining,
            npcFriendshipHearts,
            unlocks);

        if (nowAccess.CanEnter)
            return new NpcMeetabilityResult(true, "", "", false);

        // 情况 A：只是当前建筑还没到开门时间（如 08:30 在居民家，09:00 开门），且好感足够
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
                // 如果开门之前他就先出门去了可进地点，优先报那个更早的地点
                var earlierStop = upcomingStops
                    .Where(s => s.TimeOfDay >= currentTimeOfDay && s.TimeOfDay < nowAccess.OpensAtTime)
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

        // 情况 B：当前门锁/休店/好感不足，顺着后续日程找第一个玩家能进入的地点
        foreach (var stop in upcomingStops.Where(s => s.TimeOfDay >= currentTimeOfDay).OrderBy(s => s.TimeOfDay))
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
                return new NpcMeetabilityResult(
                    false,
                    nowAccess.BlockReason,
                    $"{AdvisorRuleEngine.FormatTime(stop.TimeOfDay)}去{stop.LocationDisplayName}可遇",
                    false);
            }
        }

        return new NpcMeetabilityResult(false, nowAccess.BlockReason, "今日不出门，暂无法见面", true);
    }
}
