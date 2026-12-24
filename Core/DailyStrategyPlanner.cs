using System.Text;
using PocketJunimo.AI;

namespace PocketJunimo.Core;

public sealed record FestivalScheduleInfo(
    string VenueInternalName,
    string VenueDisplayName,
    int StartTime,
    int EndTime);

public sealed record PlannedNpcGift(
    NpcProfile Npc,
    GiftMatchItem Gift,
    string LocationOrMeetText,
    bool IsAvailableNow);

public sealed record SkippedNpcEntry(
    string DisplayName,
    string Reason);

public sealed class DailyStrategySkeleton
{
    public List<string> HardBoundaries { get; } = new();
    public string SeasonStageFocus { get; set; } = "";
    public string BestFishingSpotHint { get; set; } = "";
    public List<string> P0MustDo { get; } = new();
    public string P1MainAxis { get; set; } = "";
    /// <summary>结合真实存档进度算出的「今日最值基建/换季动作」（如换季买种、明日雨天升水壶、买24格背包、造优质洒水器、找罗宾建鸡舍畜棚）。</summary>
    public string ProgressionAction { get; set; } = "";
    public List<PlannedNpcGift> AllocatedNpcGifts { get; } = new();
    public List<string> P2OnTheWay { get; } = new();
    public List<SkippedNpcEntry> P3SkippedNpcs { get; } = new();
    public List<string> PlantingDeadlineNotes { get; } = new();

    /// <summary>生成可直接展示给零 API 玩家的免费离线版「今日顺路动线」。</summary>
    public string BuildOfflineRouteAdvice(DayContextSnapshot ctx)
    {
        var lines = new List<string>();

        if (AllocatedNpcGifts.Count > 0)
        {
            var carry = AllocatedNpcGifts
                .GroupBy(x => (
                    Name: x.Gift.DisplayName,
                    Source: string.IsNullOrWhiteSpace(x.Gift.SourceLabel) || x.Gift.SourceLabel == "背包"
                        ? "背包已有"
                        : x.Gift.SourceLabel))
                .Select(g => $"{g.Key.Name}x{g.Count()}({g.Key.Source})");
            lines.Add($"出门携带：{string.Join("、", carry)}");
        }

        string startClock = AdvisorRuleEngine.FormatTime(ctx.TimeOfDay);
        if (ctx.IsFestivalToday)
        {
            if (DailyStrategyPlanner.TryGetFestivalInfo(ctx.Season, ctx.DayOfMonth, out var fest))
            {
                bool isNightFest = fest.StartTime >= 2000;
                string prep = ctx.IsRaining || ctx.Season == "winter"
                    ? "整理农舍与背包"
                    : "收菜浇水并整理背包";
                lines.Add($"{startClock} {prep}（注意：{AdvisorRuleEngine.FormatTime(fest.StartTime)}前{fest.VenueDisplayName}封锁布置，切勿提前前往）。");
                if (isNightFest)
                    lines.Add("09:00 白天正常去矿井或未封锁区域活动，留足体力。");
                string afterStr = fest.StartTime >= 2000 ? "24:00" : "22:00";
                lines.Add($"{AdvisorRuleEngine.FormatTime(fest.StartTime)} 准点前往{fest.VenueDisplayName}参加「{ctx.FestivalName}」（{AdvisorRuleEngine.FormatTime(fest.StartTime)}-{AdvisorRuleEngine.FormatTime(fest.EndTime)}，散场即跳 {afterStr} 回农舍，勿排节后行程）。");
            }
            else
            {
                string prep = ctx.IsRaining || ctx.Season == "winter"
                    ? "整理农舍与背包，备好节日物品"
                    : "收菜浇水并备好节日物品";
                lines.Add($"{startClock} {prep}。");
                lines.Add($"准点前往参加「{ctx.FestivalName}」（散场即跳 22:00 回农舍，勿排节后行程）。");
            }
        }
        else
        {
            if (ctx.TimeOfDay < 900)
            {
                string morningTask = ctx.IsRaining || ctx.IsLightning || ctx.IsGreenRainToday
                    ? "今日下雨免浇水，整理背包工具即可早出门"
                    : (ctx.Season == "winter" ? "冬季室外免浇水，看电视整理工具后出门" : "先收菜浇水、看电视后整理背包出门");
                lines.Add($"{startClock} {morningTask}。");
            }

            if (!string.IsNullOrWhiteSpace(ProgressionAction))
            {
                string progTime = ctx.TimeOfDay < 900 ? "09:00" : startClock;
                lines.Add($"{progTime} 今日基建：{ProgressionAction}。");
            }

            if (!string.IsNullOrWhiteSpace(P1MainAxis))
            {
                string axisTime = ctx.TimeOfDay < 830 ? "08:30" : startClock;
                lines.Add($"{axisTime} 主轴：{P1MainAxis}。");
            }

            if (AllocatedNpcGifts.Count > 0)
            {
                var giftParts = AllocatedNpcGifts.Take(2).Select(a =>
                    a.IsAvailableNow
                        ? $"{a.LocationOrMeetText}遇{a.Npc.DisplayName}送{a.Gift.DisplayName}"
                        : $"{a.LocationOrMeetText}送{a.Npc.DisplayName}{a.Gift.DisplayName}");
                lines.Add($"顺路送礼：{string.Join("；", giftParts)}。");
            }

            if (!ctx.IsJojaRoute && ctx.ReadyBundleItems.Count > 0)
            {
                var sample = string.Join("、", ctx.ReadyBundleItems.Take(3).Select(b => b.DisplayName));
                lines.Add($"顺路献祭：经过镇上可顺手交仓库已齐的 {sample}（共{ctx.ReadyBundleItems.Count}项）。");
            }
        }

        if (P3SkippedNpcs.Count > 0)
        {
            string skips = string.Join("、", P3SkippedNpcs.Take(3).Select(s => $"{s.DisplayName}({s.Reason})"));
            lines.Add($"今日可跳过：{skips}。");
        }

        return string.Join("\n", lines);
    }
}

/// <summary>
/// 确定性每日策略骨架规划器（纯逻辑，零游戏运行库依赖）：
/// 先由代码算死硬边界、当季深层攻略侧重、最优钓鱼水域、共享礼物唯一预分配与 P0~P3 优先级骨架，
/// 再交由 AI 润色串联（或直接供无 API 玩家免费离线使用）。
/// </summary>
public static class DailyStrategyPlanner
{
    public static DailyStrategySkeleton Build(
        DayContextSnapshot ctx,
        IReadOnlyList<ProgressiveTip> dailyTips,
        IReadOnlyList<QuestAdvice> quests,
        IReadOnlyList<NpcProfile> trackedNpcs)
    {
        var plan = new DailyStrategySkeleton();
        string season = (ctx.Season ?? "spring").Trim().ToLowerInvariant();
        bool isWetWeather = ctx.IsRaining || ctx.IsLightning || ctx.IsGreenRainToday;
        int dayOfWeekNum = ctx.DayOfMonth % 7; // 0=周日, 3=周三, 5=周五, 6=周六

        // 1. 硬边界层
        if (ctx.IsFestivalToday)
        {
            string festName = string.IsNullOrWhiteSpace(ctx.FestivalName) ? "今日节日" : ctx.FestivalName;
            if (TryGetFestivalInfo(season, ctx.DayOfMonth, out var fest))
            {
                string startStr = AdvisorRuleEngine.FormatTime(fest.StartTime);
                string endStr = AdvisorRuleEngine.FormatTime(fest.EndTime);
                string afterStr = fest.StartTime >= 2000 ? "24:00" : "22:00";
                string townExtra = fest.VenueInternalName.Equals("Town", StringComparison.OrdinalIgnoreCase)
                    ? "（含镇上所有商铺与居民家）"
                    : "";
                plan.HardBoundaries.Add($"今日「{festName}」{startStr}-{endStr}在{fest.VenueDisplayName}举办：{startStr}前{fest.VenueDisplayName}{townExtra}全程封锁布置中，严禁提前安排前往；散场直接跳{afterStr}回农舍，严禁安排节后行程");
            }
            else
            {
                plan.HardBoundaries.Add($"今日为节日「{festName}」，入场结束后会直接跳到22:00回农舍，严禁安排节后行程");
            }
        }
        if (isWetWeather)
            plan.HardBoundaries.Add("今日下雨免浇水，严禁叫玩家浇地浪费时间");
        else if (season == "winter")
            plan.HardBoundaries.Add("冬季室外无常规作物（仅温室/野种子需照料）");

        plan.HardBoundaries.Add("24:00前收工回床（最迟02:00防晕倒）");

        // 2. 当季深层阶段侧重 & 最优钓鱼水域（结合已持有库存与献祭缺口，不推荐重复钓箱子里已有的木跃鱼等）& 下种死线
        plan.SeasonStageFocus = BuildSeasonStageFocus(ctx.Year, season, ctx.DayOfMonth, ctx.IsJojaRoute);
        plan.BestFishingSpotHint = BuildBestFishingSpotHint(ctx, isWetWeather);
        BuildPlantingDeadlines(plan.PlantingDeadlineNotes, season, ctx.DayOfMonth);

        // 3. 确定性共享礼物唯一预分配（从源头彻底消灭“1个黄水晶分给2人”）
        AllocateNpcGiftsDeterministically(ctx, trackedNpcs, plan);

        // 4. P0 绝对限时 / 必做节点
        if (ctx.IsGreenRainToday)
            plan.P0MustDo.Add("绿雨日全年仅1天：优先带镰刀/斧头全图收苔藓与蕨菜");
        if (ctx.IsFestivalToday)
        {
            if (TryGetFestivalInfo(season, ctx.DayOfMonth, out var fest))
            {
                string startStr = AdvisorRuleEngine.FormatTime(fest.StartTime);
                string endStr = AdvisorRuleEngine.FormatTime(fest.EndTime);
                if (fest.StartTime >= 2000)
                    plan.P0MustDo.Add($"今晚{startStr}-{endStr}在{fest.VenueDisplayName}参加「{ctx.FestivalName}」（白天避开封锁中的{fest.VenueDisplayName}，可照常下矿/农场/林间活动）");
                else
                    plan.P0MustDo.Add($"{startStr}-{endStr}准点去{fest.VenueDisplayName}参加「{ctx.FestivalName}」（{startStr}前{fest.VenueDisplayName}封锁布置，节前仅做农场内务）");
            }
            else
            {
                plan.P0MustDo.Add($"准点参加节日「{ctx.FestivalName}」（节前只做农场内务/准备）");
            }
        }

        foreach (var bdayAlloc in plan.AllocatedNpcGifts.Where(a => a.Npc.IsBirthdayToday))
            plan.P0MustDo.Add($"今日{bdayAlloc.Npc.DisplayName}生日(8倍好感)：送{bdayAlloc.Gift.DisplayName}({bdayAlloc.LocationOrMeetText})");

        if (ctx.IsBooksellerToday)
            plan.P0MustDo.Add("今日书商来访（镇上右上高地），可顺路看技能书");
        if (ctx.IsTravelingCartToday && !ctx.IsFestivalToday)
            plan.P0MustDo.Add("今日猪车(煤矿森林 06:00-20:00)，顺路看献祭/稀有货");
        if (dayOfWeekNum == 0 || dayOfWeekNum == 3)
            plan.P0MustDo.Add("起床顺手看电视「酱料女王」学菜谱");
        if (!isWetWeather && season != "winter" && ctx.TimeOfDay < 900)
            plan.P0MustDo.Add("晴天晨间先收菜浇水、喂动物");

        // 5. P1 今日核心主轴（一次只抓 1 个，结合真实矿井进度、钓鱼水域或换季播种）
        plan.ProgressionAction = BuildProgressionAction(ctx);
        if (!string.IsNullOrWhiteSpace(plan.ProgressionAction)
            && (ctx.DayOfMonth == 1 || plan.ProgressionAction.Contains("明日下雨") || plan.ProgressionAction.Contains("24 格背包")))
        {
            plan.P0MustDo.Add(plan.ProgressionAction);
        }

        plan.P1MainAxis = BuildP1MainAxis(ctx, season, isWetWeather, plan.BestFishingSpotHint, dailyTips);

        // 6. P2 同方向顺路高性价比支线
        string hayWarning = BuildWinterHayWarning(ctx);
        if (!string.IsNullOrWhiteSpace(hayWarning) && (season == "winter" || (season == "fall" && ctx.DayOfMonth >= 24)))
            plan.P0MustDo.Add(hayWarning);

        if (!ctx.IsJojaRoute && ctx.ReadyBundleItems.Count > 0 && !ctx.IsFestivalToday)
        {
            string items = string.Join("、", ctx.ReadyBundleItems.Take(3).Select(b => b.DisplayName));
            plan.P2OnTheWay.Add($"社区中心可交材料已齐({ctx.ReadyBundleItems.Count}项：{items})，经过镇上顺手交");
        }

        foreach (var alloc in plan.AllocatedNpcGifts.Where(a => !a.Npc.IsBirthdayToday))
        {
            string quota = $"本周{Math.Min(alloc.Npc.GiftsThisWeek, 2)}/2";
            string src = string.IsNullOrWhiteSpace(alloc.Gift.SourceLabel) ? "背包" : alloc.Gift.SourceLabel;
            string loveTag = alloc.Gift.IsLoved ? "最爱," : "";
            plan.P2OnTheWay.Add($"送{alloc.Npc.DisplayName}({quota})：{alloc.Gift.DisplayName}({loveTag}{src}) @ {alloc.LocationOrMeetText}");
        }

        foreach (var q in quests.Take(2))
        {
            if (string.IsNullOrWhiteSpace(q.TargetItemName))
                continue;
            if (q.TotalOwned >= q.RequiredCount && !string.IsNullOrWhiteSpace(q.TargetNpcDisplayName))
                plan.P2OnTheWay.Add($"任务「{q.Title}」物品已齐，顺路交与{q.TargetNpcDisplayName}");
            else if (!string.IsNullOrWhiteSpace(q.HintLevel1))
                plan.P2OnTheWay.Add($"任务「{q.Title}」缺{q.TargetItemName}x{q.RequiredCount}（{q.HintLevel1.TrimEnd('。')}）");
        }

        return plan;
    }

    private static string BuildP1MainAxis(
        DayContextSnapshot ctx,
        string season,
        bool isWetWeather,
        string fishingSpotHint,
        IReadOnlyList<ProgressiveTip> dailyTips)
    {
        if (ctx.IsGreenRainToday)
            return "全图割苔藓/砍怪树收集1.6限定资源";
        if (ctx.IsFestivalToday)
        {
            if (TryGetFestivalInfo(season, ctx.DayOfMonth, out var fest) && fest.StartTime >= 2000)
                return $"白天避开封锁中的{fest.VenueDisplayName}，照常下矿/农场整理/林间活动，{AdvisorRuleEngine.FormatTime(fest.StartTime)}准点参加「{ctx.FestivalName}」";
            return $"以「{ctx.FestivalName}」为主，节前做轻度内务";
        }
        if (season == "winter" && ctx.DayOfMonth is >= 15 and <= 17 && ctx.TimeOfDay >= 1500)
            return "17:00后前往海滩夜市与潜艇钓鱼（水滴鱼/珍珠）";
        if (ctx.DayOfMonth == 1 && season is "spring" or "summer" or "fall")
            return season switch
            {
                "spring" => "春1日开局清田播种，留体力并顺路去皮埃尔买种子",
                "summer" => "夏1日换季买种与大面积播种（首选蓝莓/甜瓜）",
                _ => "秋1日换季买种与大面积播种（首选蔓越莓/南瓜）"
            };
        if (isWetWeather)
            return $"趁免浇水优先钓鱼：{fishingSpotHint}";
        if (ctx.DailyLuck >= 0.02 && ctx.Stamina >= 120)
        {
            if (ctx.DeepestMineLevel >= 120)
                return "好运日适合下矿刷矿石或探索深层矿洞（普通矿井已通120层）";
            if (ctx.DeepestMineLevel is >= 0 and < 80)
                return $"好运日优先下矿冲层（当前最深{ctx.DeepestMineLevel}层，冲到80层开电梯拿金矿造洒水器）";
            if (ctx.DeepestMineLevel is >= 80 and < 120)
                return $"好运日优先下矿冲层（当前最深{ctx.DeepestMineLevel}层，冲120层拿骷髅钥匙）";
            return "好运日优先下矿冲层（每5层开电梯，攒矿石造洒水器/升工具）";
        }
        if (ctx.DailyLuck <= -0.02 || ctx.Stamina < 90)
            return "运势/体力偏低不硬冲矿，优先镇上跑腿、社交送礼、采集或整理农场";

        var actTip = dailyTips.FirstOrDefault(t => t.Id.StartsWith("ACT-", StringComparison.OrdinalIgnoreCase));
        if (actTip is not null)
            return $"{actTip.Title}（{actTip.Level1.TrimEnd('。')}）";

        return $"常规推进：按需钓鱼（{fishingSpotHint}）或矿井推进5层";
    }

    public static string BuildBestFishingSpotHint(string season, int day, bool isWetWeather)
        => BuildBestFishingSpotHint(new DayContextSnapshot { Season = season, DayOfMonth = day }, isWetWeather);

    public static string BuildBestFishingSpotHint(DayContextSnapshot ctx, bool isWetWeather)
    {
        string season = (ctx.Season ?? "spring").Trim().ToLowerInvariant();
        int day = ctx.DayOfMonth;

        bool NeedsBundleFish(string bareId)
            => !ctx.IsJojaRoute
            && ctx.MissingBundleItemIds.Contains(bareId)
            && !ctx.OwnedItemIds.Contains(bareId);

        return season switch
        {
            "spring" => isWetWeather
                ? "春雨天必去鹈鹕镇/煤矿森林河流（全天高价鲶鱼）"
                : "春晴天首选山区湖泊（大口黑鲈稳健、鲤鱼补体力）",
            "summer" => NeedsBundleFish("128")
                ? "夏季首选海滩（献祭缺河豚：晴天12:00-16:00；18:00后大海参、全天金枪鱼/比目鱼）"
                : (NeedsBundleFish("698")
                    ? "夏季首选海滩（18:00后大海参、全天金枪鱼/比目鱼）；献祭缺鲟鱼可去山区湖泊(06:00-19:00)"
                    : "夏季首选海滩（18:00后大海参、全天金枪鱼/比目鱼）或山区湖泊（大口黑鲈/鲟鱼）"),
            "fall" => isWetWeather
                ? (NeedsBundleFish("140") || NeedsBundleFish("148")
                    ? "秋雨天首选河流（全天鲶鱼+12:00后大眼鱼）或16:00后海滩（鳗鱼）"
                    : "秋雨天首选河流（全天高价鲶鱼）或18:00后海滩（大海参/鳗鱼）")
                : (NeedsBundleFish("734")
                    ? "秋晴天首选海滩（18:00后大海参）或河流（虎纹鳟鱼/鲑鱼）；献祭缺木跃鱼可去秘密森林补钓"
                    : "秋晴天首选海滩（18:00后大海参/全天海参）或河流（虎纹鳟鱼/鲑鱼）"),
            "winter" => day is >= 15 and <= 17
                ? "冬季夜市(15~17日)17:00后必去夜市潜艇（水滴鱼/珍珠）；白天选山区湖泊（鲟鱼）"
                : "冬季首选山区湖泊（06:00-19:00鲟鱼最稳）",
            _ => "优先选择当季高收益水域"
        };
    }

    public static string BuildSeasonStageFocus(int year, string season, int day, bool isJojaRoute)
    {
        if (year <= 1)
        {
            return season switch
            {
                "spring" when day <= 12 => "Y1春初：种土豆/防风草攒钱备春13复活节买草莓；前期花钱可优先考虑扩背包(2000g)与鱼竿",
                "spring" when day == 13 => "Y1春13复活节：可带足现金买草莓种子，当晚种下能收两波",
                "spring" when day <= 19 => "Y1春中：15~18日树莓季可捡体力粮；下矿攒铜铁可为后续洒水器打底",
                "spring" => "Y1春末：勿再种长周期作物，可留现金备战夏季1日蓝莓/甜瓜",
                "summer" when day <= 15 => "Y1夏初：主力可选蓝莓(最晚15日种)与甜瓜(最晚16日种)；矿井40~80层可攒铁金造优质洒水器，若计划秋季酿酒可给橡树挂采集器",
                "summer" => "Y1夏中后：勿再补种长周期作物；矿井80层可拿金矿造洒水器，若计划秋季酿酒可提前给橡树挂采集器",
                "fall" when day <= 15 => isJojaRoute
                    ? "Y1秋初：主力可选蔓越莓与南瓜(最晚15日种)；8~11日黑莓季可捡体力粮，可铺小桶/罐头瓶提收益"
                    : "Y1秋初：主力可选蔓越莓与南瓜(最晚15日种)；8~11日黑莓季可捡体力粮，可铺加工并争取入冬前修好温室",
                "fall" => isJojaRoute
                    ? "Y1秋末：勿再种长周期作物；可整理加工产线，准备迎接冬季工具升级期"
                    : "Y1秋末：勿再种长周期作物；可收尾茶水间献祭修温室，准备迎接冬季基建期",
                "winter" when day is >= 15 and <= 17 => "Y1冬夜市(15~17日)：每晚17:00后可逛海滩夜市与潜艇钓鱼，白天适合升工具或下矿120层",
                "winter" => "Y1冬：室外免浇水，适合集中升级水壶/锄头、冲矿120层拿骷髅钥匙并规划来年布局",
                _ => "均衡推进农场、矿井与社交"
            };
        }

        return season switch
        {
            "spring" => "成熟期春季：稳步扩张高价值作物/酿酒产能，兼顾社交与长线收集",
            "summer" => "成熟期夏季：高产季优先维护酿酒/杨桃蓝莓产线与深层探矿",
            "fall" => "成熟期秋季：丰收季冲加工产能与稀有收集",
            "winter" => "成熟期冬季：趁休耕优化农场布局、升级工具与探索头骨山洞/姜岛",
            _ => "按当前目标稳步推进"
        };
    }

    private static void BuildPlantingDeadlines(List<string> notes, string season, int day)
    {
        switch (season)
        {
            case "spring":
                if (day is >= 13 and <= 16)
                    notes.Add($"花椰菜(12天)最晚春16日下种（距今{16 - day}天）");
                if (day is >= 19 and <= 22)
                    notes.Add($"土豆(6天)最晚春22日下种（距今{22 - day}天）");
                break;
            case "summer":
                if (day is >= 12 and <= 15)
                    notes.Add($"蓝莓(13天)最晚夏15日下种（距今{15 - day}天）");
                if (day is >= 13 and <= 16)
                    notes.Add($"甜瓜(12天)最晚夏16日下种（距今{16 - day}天）");
                break;
            case "fall":
                if (day is >= 12 and <= 15)
                    notes.Add($"南瓜(13天)最晚秋15日下种（距今{15 - day}天）");
                if (day is >= 18 and <= 21)
                    notes.Add($"蔓越莓(7天)最晚秋21日下种（距今{21 - day}天）");
                break;
        }
    }

    private static void AllocateNpcGiftsDeterministically(
        DayContextSnapshot ctx,
        IReadOnlyList<NpcProfile> trackedNpcs,
        DailyStrategySkeleton plan)
    {
        if (trackedNpcs is null || trackedNpcs.Count == 0)
            return;

        bool isLateWeek = ctx.DayOfMonth % 7 is 5 or 6;
        var candidates = trackedNpcs
            .Where(n => (n.IsTracked || n.IsBirthdayToday) && (n.CanGiftToday || n.IsBirthdayToday))
            .OrderByDescending(n => n.IsBirthdayToday)
            .ThenByDescending(n => isLateWeek && n.GiftsThisWeek < 2)
            .ThenByDescending(n => n.CanMeetNow)
            .ThenByDescending(n => n.HasSafeOwnedGift && n.HasOwnedLovedGift)
            .ThenByDescending(n => n.HasSafeOwnedGift)
            .ThenBy(n => n.GiftsThisWeek)
            .Take(6)
            .ToList();

        if (candidates.Count == 0)
            return;

        // 统计每件安全礼物的全图总库存（用于唯一预分配，防止同一件仅存1个的礼物被分给多人）
        var remainingStock = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var npc in candidates)
        {
            foreach (var g in npc.BackpackGifts.Concat(npc.StorageGifts))
            {
                if (string.IsNullOrWhiteSpace(g.DisplayName))
                    continue;
                int total = PromptContextBuilder.GetTotalStockForGift(npc, g.DisplayName);
                if (total > 0 && (!remainingStock.TryGetValue(g.DisplayName, out int prev) || total > prev))
                    remainingStock[g.DisplayName] = total;
            }
        }

        foreach (var npc in candidates)
        {
            if (!npc.CanMeetNow && npc.IsUnreachableToday)
            {
                plan.P3SkippedNpcs.Add(new SkippedNpcEntry(npc.DisplayName, string.IsNullOrWhiteSpace(npc.AccessBlockReason) ? "今日不可见" : npc.AccessBlockReason));
                continue;
            }

            // 节日当天只对今日生日或当前就在户外的 NPC 保留轻度提醒，其余常规室内送礼跳过
            if (ctx.IsFestivalToday && !npc.IsBirthdayToday && !npc.CanMeetNow)
            {
                plan.P3SkippedNpcs.Add(new SkippedNpcEntry(npc.DisplayName, "节日当天略过"));
                continue;
            }

            var safeGifts = npc.BackpackGifts
                .Concat(npc.StorageGifts)
                .Where(g => !g.IsCautioned)
                .OrderByDescending(g => g.IsLoved)
                .ThenByDescending(g => g.SourceLabel == "背包")
                .ThenByDescending(g => g.Quality)
                .ToList();

            GiftMatchItem? allocated = null;
            foreach (var g in safeGifts)
            {
                if (!remainingStock.TryGetValue(g.DisplayName, out int rem))
                {
                    // 测试桩未填 Count 时视为可用
                    allocated = g;
                    break;
                }
                if (rem > 0)
                {
                    allocated = g;
                    remainingStock[g.DisplayName] = rem - 1;
                    break;
                }
            }

            if (allocated is null)
            {
                string reason = safeGifts.Count > 0 ? "共享礼库存已分完" : "暂无无冲突日常礼";
                plan.P3SkippedNpcs.Add(new SkippedNpcEntry(npc.DisplayName, reason));
                continue;
            }

            string locText;
            if (!npc.CanMeetNow)
            {
                locText = string.IsNullOrWhiteSpace(npc.EarliestMeetHint)
                    ? "待可遇后再访"
                    : $"最早{npc.EarliestMeetHint}(此前切勿安排)";
            }
            else
            {
                int mins = TravelTimeEstimator.EstimateMinutes(ctx.CurrentLocationInternalName, npc.CurrentLocationInternalName, ctx.HasHorse);
                string dist = mins <= 0 ? "同区" : $"约{mins}分";
                locText = $"{npc.CurrentLocationName}({dist})";
            }

            plan.AllocatedNpcGifts.Add(new PlannedNpcGift(npc, allocated, locText, npc.CanMeetNow));
        }
    }

    /// <summary>
    /// 基于真实动物数量、筒仓容量与现存干草数（筒仓+仓库）计算秋季/冬季过冬储粮预警（零幻觉，不养动物或干草充足时返回空串）。
    /// </summary>
    public static string BuildWinterHayWarning(DayContextSnapshot? ctx)
    {
        if (ctx is null || ctx.FarmAnimalCount <= 0)
            return "";

        string season = (ctx.Season ?? "spring").Trim().ToLowerInvariant();
        int totalHay = Math.Max(0, ctx.HayInSilos) + Math.Max(0, ctx.HayInStorage);

        if (season == "fall")
        {
            int winterNeed = ctx.FarmAnimalCount * 28;
            if (ctx.HayCapacity <= 0)
            {
                return ctx.DayOfMonth >= 12
                    ? $"现有{ctx.FarmAnimalCount}只动物但尚无筒仓！务必在秋28日前找罗宾建筒仓并割草（过冬需{winterNeed}干草，入冬野草全枯死）"
                    : $"现有{ctx.FarmAnimalCount}只动物但尚未建筒仓，建议尽早建筒仓再割草囤冬粮（过冬共需{winterNeed}干草）";
            }

            if (ctx.DayOfMonth >= 12 && totalHay < winterNeed)
            {
                int deficit = winterNeed - totalHay;
                return $"现有{ctx.FarmAnimalCount}只动物，过冬需{winterNeed}干草（现存{totalHay}，差{deficit}）；秋28日前务必割完农场野草或找玛妮补买";
            }

            return "";
        }

        if (season == "winter")
        {
            int daysLeft = Math.Max(1, 28 - ctx.DayOfMonth + 1);
            int remainNeed = ctx.FarmAnimalCount * daysLeft;
            if (totalHay < remainNeed)
            {
                int deficit = remainNeed - totalHay;
                return $"现有{ctx.FarmAnimalCount}只动物，余冬{daysLeft}天需{remainNeed}干草（现存{totalHay}，差{deficit}）；趁玛妮开门(周三~周日)补买干草并确认放好加热器";
            }
        }

        return "";
    }

    /// <summary>
    /// 基于真实存档进度（换季首日、明日下雨、12格背包、0洒水器、未建筒仓/鸡舍/畜棚）生成当天最值得执行的 1 条基建/发育动作。
    /// </summary>
    public static string BuildProgressionAction(DayContextSnapshot? ctx)
    {
        if (ctx is null || ctx.IsFestivalToday)
            return "";

        string season = (ctx.Season ?? "spring").Trim().ToLowerInvariant();
        int day = ctx.DayOfMonth;
        int dayOfWeek = day % 7; // 0=周日, 2=周二, 3=周三, 5=周五

        // 1. 换季首日：全年最关键的买种播种日
        if (day == 1 && season is "spring" or "summer" or "fall")
        {
            return season switch
            {
                "spring" when ctx.Year <= 1 => "春1日开局：先清田种下防风草，有余钱去皮埃尔买土豆/四季豆种子",
                "summer" => "夏1日换季播种日：优先去皮埃尔买蓝莓/甜瓜主力种子并当天种下（别错过首轮收成）",
                "fall" => "秋1日换季播种日：优先去皮埃尔买蔓越莓/南瓜主力种子并当天种下",
                _ => ""
            };
        }

        // 2. 明日下雨 -> 今日浇完地后送水壶去克林特升级（零耽误种地）
        bool clintOpenToday = !(ctx.IsCommunityCenterComplete && dayOfWeek == 5) && ctx.TimeOfDay < 1540;
        if (clintOpenToday
            && !ctx.IsToolBeingUpgraded
            && day < 28
            && season != "winter"
            && ctx.IsRainingTomorrow
            && ctx.WateringCanUpgradeLevel is >= 0 and < 2)
        {
            int cost = ctx.WateringCanUpgradeLevel == 0 ? 2000 : 5000;
            if (ctx.Money >= cost)
            {
                string mat = ctx.WateringCanUpgradeLevel == 0 ? "5铜锭+2000g" : "5铁锭+5000g";
                return $"明日下雨免浇水：今天浇完地后，16:00前带水壶与{mat}去克林特升级（后天取回零耽误）";
            }
        }

        // 3. 12 格背包急需扩容到 24 格
        bool pierreOpenToday = !(dayOfWeek == 3 && !ctx.IsCommunityCenterComplete) && ctx.TimeOfDay < 1640;
        bool savingForStrawberry = ctx.Year <= 1 && season == "spring" && day is >= 11 and <= 13 && ctx.Money < 3500;
        if (pierreOpenToday
            && !savingForStrawberry
            && ctx.MaxInventorySlots is > 0 and <= 12
            && ctx.Money >= 2000)
        {
            return "资金已够 2,000g：09:00-17:00顺路去皮埃尔柜台右侧买 24 格背包（告别12格爆包）";
        }

        // 4. 耕种满 6 级但农场 0 洒水器
        if (ctx.FarmSprinklerCount == 0 && ctx.FarmingLevel >= 6 && season != "winter")
        {
            return "耕种已6级但农场0洒水器：优先凑铁锭+金锭+精炼石英造优质洒水器，解放每天浇水体力";
        }

        // 5. 夏/秋未建筒仓/鸡舍/畜棚且资金达标（罗宾周二休息）
        bool robinOpenToday = dayOfWeek != 2 && ctx.TimeOfDay < 1600;
        if (robinOpenToday
            && !ctx.HasGreenhouseUnlocked
            && !ctx.IsJojaRoute
            && ctx.Year <= 1
            && season is "summer" or "fall"
            && ctx.HighestCoopTier >= 0)
        {
            if (ctx.HayCapacity <= 0 && ctx.Money >= 500)
                return "顺路带100石+10黏土+5铜锭+100g找罗宾建筒仓，之后割草自动存干草";
            if (ctx.HighestCoopTier == 0 && ctx.Money >= 4000)
                return "资金已够：带300木+100石+4000g找罗宾建鸡舍，提前为入冬前温室动物包打底";
            if (ctx.HighestBarnTier == 0 && ctx.Money >= 6000)
                return "资金已够：带350木+150石+6000g找罗宾建畜棚，提前为入冬前温室大号奶打底";
        }

        return "";
    }

    /// <summary>生成精简的真实存档基建进度摘要，供 AI「资源与任务取舍」精准决策。</summary>
    public static string BuildInfrastructureSummary(DayContextSnapshot? ctx)
    {
        if (ctx is null)
            return "";

        var parts = new List<string>();
        if (ctx.MaxInventorySlots is > 0 and < 36)
            parts.Add($"背包{ctx.MaxInventorySlots}格");
        if (ctx.DeepestMineLevel >= 0)
            parts.Add(ctx.DeepestMineLevel >= 120 ? "矿井已通120层" : $"矿井最深{ctx.DeepestMineLevel}层");
        if (ctx.FarmingLevel >= 0)
            parts.Add($"耕种{ctx.FarmingLevel}级");
        if (ctx.FarmSprinklerCount >= 0)
            parts.Add($"农场洒水器{ctx.FarmSprinklerCount}台");
        if (ctx.HighestCoopTier >= 0 || ctx.HighestBarnTier >= 0)
        {
            string silo = ctx.HayCapacity > 0 ? "有筒仓" : "无筒仓";
            string coop = ctx.HighestCoopTier switch { 1 => "普通鸡舍", 2 => "大鸡舍", 3 => "豪华鸡舍", _ => "无鸡舍" };
            string barn = ctx.HighestBarnTier switch { 1 => "普通畜棚", 2 => "大畜棚", 3 => "豪华畜棚", _ => "无畜棚" };
            parts.Add($"{silo}/{coop}/{barn}");
        }

        return string.Join(" | ", parts);
    }

    /// <summary>
    /// 返回星露谷原版 8 大封锁会场型节日的精确开放时间与会场地图（开放前会场处于“正在布置中”不可进入状态）。
    /// </summary>
    public static bool TryGetFestivalInfo(string? season, int dayOfMonth, out FestivalScheduleInfo info)
    {
        string s = (season ?? "").Trim().ToLowerInvariant();
        info = (s, dayOfMonth) switch
        {
            ("spring", 13) => new FestivalScheduleInfo("Town", "鹈鹕镇广场", 900, 1400),
            ("spring", 24) => new FestivalScheduleInfo("Forest", "煤矿森林", 900, 1400),
            ("summer", 11) => new FestivalScheduleInfo("Beach", "海滩", 900, 1400),
            ("summer", 28) => new FestivalScheduleInfo("Beach", "海滩", 2200, 2400),
            ("fall", 16) => new FestivalScheduleInfo("Town", "鹈鹕镇广场", 900, 1500),
            ("fall", 27) => new FestivalScheduleInfo("Town", "鹈鹕镇广场", 2200, 2350),
            ("winter", 8) => new FestivalScheduleInfo("Forest", "煤矿森林", 900, 1400),
            ("winter", 25) => new FestivalScheduleInfo("Town", "鹈鹕镇广场", 900, 1400),
            _ => default!
        };
        return info is not null;
    }
}
