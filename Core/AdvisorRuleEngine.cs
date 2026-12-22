using PocketJunimo.Knowledge;

namespace PocketJunimo.Core;

/// <summary>
/// 确定性本地规则引擎（0 费用、毫秒级、完全可离线测试）。
/// 按用户核验的 1.6 策略规则生成每日活动倾向与渐进式提示。
/// </summary>
public sealed class AdvisorRuleEngine
{
    private readonly GuideRepository _guide;

    public AdvisorRuleEngine(GuideRepository guide)
    {
        _guide = guide ?? throw new ArgumentNullException(nameof(guide));
    }

    public IReadOnlyList<ProgressiveTip> BuildDailyTips(DayContextSnapshot ctx)
    {
        var tips = new List<ProgressiveTip>();

        // 1. 跨季动态事件（绿雨今日/明日、书商、猪车）
        if (ctx.IsGreenRainToday)
            AddDynamicEventTip(tips, "GreenRainToday", isSpecial: true);

        if (ctx.IsGreenRainTomorrow)
            AddDynamicEventTip(tips, "GreenRainTomorrow", isSpecial: true);

        if (ctx.IsBooksellerToday)
            AddDynamicEventTip(tips, "BooksellerToday", isSpecial: true);

        if (ctx.IsTravelingCartToday)
            AddDynamicEventTip(tips, "TravelingCartToday", isSpecial: false);

        // 2. 四季固定里程碑、节日与换季提醒
        var milestones = _guide.GetMilestonesForDay(ctx.Season, ctx.DayOfMonth, ctx.Year);
        foreach (var m in milestones)
        {
            string level2 = m.Level2;
            string level3 = m.Level3;

            // 春 11~13 复活节草莓种子：结合玩家当前金币给出确定性预算参考
            if (m.Id is "SP-11" or "SP-13" && ctx.Money >= 100)
            {
                int affordable = ctx.Money / 100;
                level3 = $"{level3}（按你当前 {ctx.Money}g 预算，最多可买 {affordable} 颗）";
            }

            tips.Add(new ProgressiveTip
            {
                Id = m.Id,
                Tag = IsFestivalOrCriticalMilestone(m.Id) ? "节点" : "季节",
                Title = m.Title,
                Level1 = m.Level1,
                Level2 = level2,
                Level3 = level3,
                Priority = m.Priority,
                IsSpecialAlert = m.Priority >= 85
            });
        }

        // 3. 雨天高优先级献祭鱼提醒（仅当今天下雨且献祭仍缺本季雨天鱼时附加）
        if (ctx.IsRaining && !ctx.IsGreenRainToday)
        {
            var rainFish = _guide.FindFishForSeasonAndWeather(ctx.Season, isRaining: true);
            var neededToday = rainFish
                .Where(f => (ctx.MissingBundleItemIds.Count == 0 || ctx.MissingBundleItemIds.Contains(f.ItemId))
                    && !ctx.OwnedItemIds.Contains(f.ItemId))
                .ToList();

            if (neededToday.Count > 0)
            {
                string fishNames = string.Join("、", neededToday.Select(f => f.NameZh));
                string detailLines = string.Join("；", neededToday.Select(f => $"{f.NameZh}（{f.Level2}）"));
                tips.Add(new ProgressiveTip
                {
                    Id = "RAIN-FISH",
                    Tag = "雨天",
                    Title = "雨天限定鱼窗口",
                    Level1 = "今天下着雨，河边或海边藏着只在雨天现身的鱼类，出门不妨带根鱼竿。",
                    Level2 = $"本季雨天重点鱼：{detailLines}",
                    Level3 = ctx.MissingBundleItemIds.Count > 0
                        ? $"你社区中心目前仍缺：{fishNames}，错过本季雨天可能要等下一年，今天优先级很高。"
                        : $"重点关注 {fishNames}，雨天免浇水正好腾出体力去钓。",
                    Priority = 86,
                    IsSpecialAlert = ctx.MissingBundleItemIds.Count > 0
                });
            }
        }

        // 4. 跨季长线里程碑（每天最多 1 条当下最紧迫的确定性提醒，已解锁自动静默）
        var longTermTip = LongTermMilestoneTracker.BuildPrimaryTip(ctx);
        if (longTermTip is not null)
            tips.Add(longTermTip);

        // 5. 每日活动倾向（种植 / 下矿 / 钓鱼）
        tips.Add(BuildActivityRecommendation(ctx));

        return tips.OrderByDescending(t => t.Priority).ToList();
    }

    public bool HasSpecialAlert(IReadOnlyList<ProgressiveTip> tips, IReadOnlyList<NpcProfile> trackedNpcs)
    {
        if (tips.Any(t => t.IsSpecialAlert))
            return true;
        return trackedNpcs.Any(n => n.IsBirthdayToday);
    }

    /// <summary>
    /// 为晨间简报筛选并智能排序关注 NPC：
    /// 优先级：今日生日 > 今日可送礼且手头有最爱礼物 > 按游戏天数轮换，保证多位关注 NPC 都能被照顾到。
    /// </summary>
    public static List<NpcProfile> OrderMorningFocusNpcs(
        IReadOnlyList<NpcProfile> allNpcs,
        int dayOfMonth,
        int year)
    {
        var candidates = allNpcs
            .Where(n => n.IsTracked || n.IsBirthdayToday)
            .ToList();

        if (candidates.Count <= 1)
            return candidates;

        int daySeed = Math.Max(0, (year - 1) * 112 + (dayOfMonth - 1));
        int count = candidates.Count;

        return candidates
            .Select((npc, idx) => new
            {
                Npc = npc,
                BirthdayRank = npc.IsBirthdayToday ? 0 : 1,
                GiftReadyRank = (npc.CanGiftToday && npc.HasOwnedLovedGift) ? 0 : 1,
                RotationOrder = (idx + daySeed) % count
            })
            .OrderBy(x => x.BirthdayRank)
            .ThenBy(x => x.GiftReadyRank)
            .ThenBy(x => x.RotationOrder)
            .Select(x => x.Npc)
            .ToList();
    }

    public ProgressiveTip BuildActivityRecommendation(DayContextSnapshot ctx)
    {
        string seasonLower = ctx.Season.Trim().ToLowerInvariant();
        string luckLabel = FormatLuckLabel(ctx.DailyLuck);

        if (ctx.IsGreenRainToday)
        {
            return new ProgressiveTip
            {
                Id = "ACT-GREENRAIN",
                Tag = "今日倾向",
                Title = "采集优先（苔藓与蕨菜）",
                Level1 = "今天是稀有的绿雨日，建议把时间留给镰刀与斧头，到处收割一波。",
                Level2 = $"今日运势：{luckLabel}；全图刷新大量苔藓、纤维与临时蕨菜树。",
                Level3 = "今天不用浇水且一年只有一次，下矿和常规钓鱼都可以往后放一放。",
                Priority = 80,
                IsSpecialAlert = true
            };
        }

        if (seasonLower == "winter")
        {
            string l1 = ctx.DailyLuck >= 0.02
                ? "冬日农田休耕且今天手气不错，很适合下矿冲层或整理装备。"
                : "冬日露天不用种田，适合悠闲钓鱼、升级工具或找镇上朋友串门。";
            return new ProgressiveTip
            {
                Id = "ACT-WINTER",
                Tag = "今日倾向",
                Title = ctx.DailyLuck >= 0.02 ? "下矿与升级优先" : "钓鱼与社交优先",
                Level1 = l1,
                Level2 = $"冬季剩余 {ctx.DaysLeftInSeason} 天 | 今日运势：{luckLabel}。",
                Level3 = "冬季升级水壶和锄头不会耽误农作物；顺路可清空矿井 120 层并推进意向 NPC 好感。",
                Priority = 70
            };
        }

        if (ctx.IsRaining)
        {
            if (ctx.DailyLuck >= 0.02)
            {
                return new ProgressiveTip
                {
                    Id = "ACT-RAIN-MINE",
                    Tag = "今日倾向",
                    Title = "下矿 / 钓鱼（省下浇水体力）",
                    Level1 = "雨天免去浇水，加上今天运势不错，下矿冲层或去水边碰运气都很顺。",
                    Level2 = $"天气：雨天 | 运势：{luckLabel} | 本季剩余 {ctx.DaysLeftInSeason} 天。",
                    Level3 = "若本季献祭雨天鱼还没齐，可先花半天钓鱼，再拿剩余体力进矿洞刷矿石与梯子。",
                    Priority = 72
                };
            }

            return new ProgressiveTip
            {
                Id = "ACT-RAIN-FISH",
                Tag = "今日倾向",
                Title = "钓鱼 / 整理农场（雨天免浇水）",
                Level1 = "今天下雨不用浇水，省下的体力拿去钓鱼、砍树或跑跑任务挺划算。",
                Level2 = $"天气：雨天 | 运势：{luckLabel} | 本季剩余 {ctx.DaysLeftInSeason} 天。",
                Level3 = "运势不算特别旺，与其硬冲深矿层，不如把雨天限定鱼和日常材料补齐。",
                Priority = 72
            };
        }

        if (ctx.DailyLuck >= 0.07)
        {
            return new ProgressiveTip
            {
                Id = "ACT-LUCK-HIGH",
                Tag = "今日倾向",
                Title = "大吉日：适合下矿冲层",
                Level1 = "今天运势很旺，照料完田地后非常适合进矿洞探险或开晶球。",
                Level2 = $"天气：晴朗 | 运势：{luckLabel}（+{ctx.DailyLuck:0.000}） | 本季剩余 {ctx.DaysLeftInSeason} 天。",
                Level3 = "大吉日矿洞出梯子、矿脉与宝箱的概率明显提升，带上树莓/黑莓等口粮多冲几层电梯很赚。",
                Priority = 72
            };
        }

        if (ctx.DailyLuck <= -0.07)
        {
            return new ProgressiveTip
            {
                Id = "ACT-LUCK-LOW",
                Tag = "今日倾向",
                Title = "农务 / 钓鱼 / 社交（运势偏低）",
                Level1 = "今天运势有点低迷，不如安心打理农田、钓鱼或找镇上朋友聊聊天。",
                Level2 = $"天气：晴朗 | 运势：{luckLabel}（{ctx.DailyLuck:0.000}） | 本季剩余 {ctx.DaysLeftInSeason} 天。",
                Level3 = "运势低时下矿找梯子较费体力，改做确定性收益高的种田、伐木、钓鱼或送礼更省心。",
                Priority = 70
            };
        }

        return new ProgressiveTip
        {
            Id = "ACT-BALANCED",
            Tag = "今日倾向",
            Title = "稳步种田 / 顺路社交与钓鱼",
            Level1 = "今天风和日丽、运势平稳，按自己节奏打理农田、跑任务或去水边转转就好。",
            Level2 = $"天气：晴朗 | 运势：{luckLabel} | 本季剩余 {ctx.DaysLeftInSeason} 天。",
            Level3 = ctx.DaysLeftInSeason <= 4
                ? $"距换季仅剩 {ctx.DaysLeftInSeason} 天，别再误种生长期超过剩余天数的常规作物。"
                : "平运势日适合稳步推进农场整理、补木头石头、顺路给意向 NPC 送礼。",
            Priority = 68
        };
    }

    public static string FormatSeasonZh(string season) => season.Trim().ToLowerInvariant() switch
    {
        "spring" => "春季",
        "summer" => "夏季",
        "fall" => "秋季",
        "winter" => "冬季",
        _ => season
    };

    public static string FormatWeatherZh(DayContextSnapshot ctx)
    {
        if (ctx.IsGreenRainToday) return "绿雨（苔藓雨）";
        if (ctx.IsLightning) return "雷雨";
        if (ctx.IsRaining) return "雨天";
        if (ctx.IsSnowing) return "下雪";
        return "晴天";
    }

    public static string FormatLuckLabel(double dailyLuck)
    {
        if (dailyLuck >= 0.07) return "大吉";
        if (dailyLuck >= 0.02) return "小吉";
        if (dailyLuck > -0.02) return "中平";
        if (dailyLuck > -0.07) return "略差";
        return "大凶";
    }

    public static string FormatTime(int timeOfDay)
    {
        int hour = (timeOfDay / 100) % 24;
        int minute = timeOfDay % 100;
        return $"{hour:00}:{minute:00}";
    }

    /// <summary>
    /// 格式化 NPC 日程链路并自动合并连续相同的地点标签（如 10:00 广场 -> 10:40 广场 合并为 10:00 广场；
    /// 若标签不同，如 09:00 杂货店(卧室) -> 10:30 杂货店，则保留以体现出卧室节点）。
    /// </summary>
    public static string FormatCompactSchedule(IEnumerable<(int TimeOfDay, string LocationLabel)> stops, string separator = " -> ")
    {
        var result = new List<string>();
        string? prevLabel = null;
        foreach (var (time, label) in stops.OrderBy(s => s.TimeOfDay))
        {
            if (string.IsNullOrWhiteSpace(label))
                continue;
            if (string.Equals(label, prevLabel, StringComparison.Ordinal))
                continue;
            prevLabel = label;
            result.Add($"{FormatTime(time)} {label}");
        }
        return string.Join(separator, result);
    }

    /// <summary>星露谷固定历法：每月1日为周一，每逢周日重置每周2次送礼额度。</summary>
    public static string FormatDayOfWeekZh(int dayOfMonth) => (dayOfMonth % 7) switch
    {
        1 => "周一",
        2 => "周二",
        3 => "周三",
        4 => "周四",
        5 => "周五",
        6 => "周六",
        _ => "周日"
    };

    private static readonly HashSet<string> RarePreciousItemIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "74",   // 五彩碎片
        "797",  // 珍珠
        "373",  // 黄金南瓜
        "279",  // 魔法糖冰棍
        "434",  // 星之果实
        "107",  // 恐龙蛋
        "114",  // 远古种子(古物)
        "499",  // 远古种子(种子)
        "896",  // 银河之魂
        "852"   // 龙牙
    };

    /// <summary>
    /// 评估物品作为普通日常礼物的「惜售/冲突」原因；返回空字符串表示可放心日常送。
    /// 当博物馆（仅需1个）/ 社区中心献祭 / 进行中任务有足够富余库存（总库存 > 所需数量）时，不再误判为冲突。
    /// </summary>
    public static string EvaluateGiftCaution(
        string bareItemId,
        int totalOwnedAcrossAllContainers,
        int baseSellPrice,
        bool isBook,
        bool neededForBundle,
        bool neededForMuseum,
        bool neededForActiveQuest,
        int bundleNeededCount = 1,
        int questNeededCount = 1)
    {
        if (!string.IsNullOrWhiteSpace(bareItemId) && RarePreciousItemIds.Contains(bareItemId))
            return "稀有贵重";
        if (isBook)
            return "技能书";
        if (neededForBundle && totalOwnedAcrossAllContainers <= Math.Max(1, bundleNeededCount))
            return "献祭缺";
        if (neededForMuseum && totalOwnedAcrossAllContainers <= 1)
            return "未捐博物馆";
        if (neededForActiveQuest && totalOwnedAcrossAllContainers <= Math.Max(1, questNeededCount))
            return "任务用";
        if (baseSellPrice >= 500 && totalOwnedAcrossAllContainers <= 1)
            return "贵重独苗";
        return "";
    }

    /// <summary>
    /// 慎送原因的保护优先级（数值越小越容易替代/越优先作为兜底礼物）：
    /// 0 = 无冲突安全礼；1 = 献祭缺/未捐博物馆；2 = 任务用；3 = 贵重独苗；4 = 技能书；5 = 稀有贵重。
    /// </summary>
    public static int GetCautionSeverity(string? cautionReason) => (cautionReason ?? "").Trim() switch
    {
        "" => 0,
        "献祭缺" => 1,
        "未捐博物馆" => 1,
        "任务用" => 2,
        "贵重独苗" => 3,
        "技能书" => 4,
        "稀有贵重" => 5,
        _ => 2
    };

    /// <summary>计算距下次生日的剩余天数（支持跨季与跨年，0=今天，-1=无效）。</summary>
    public static int CalculateDaysUntilBirthday(
        string currentSeason,
        int currentDay,
        string? birthdaySeason,
        int birthdayDay)
    {
        int curS = SeasonToIndex(currentSeason);
        int bdayS = SeasonToIndex(birthdaySeason);
        if (curS < 0 || bdayS < 0 || currentDay < 1 || currentDay > 28 || birthdayDay < 1 || birthdayDay > 28)
            return -1;

        int curAbs = curS * 28 + (currentDay - 1);
        int bdayAbs = bdayS * 28 + (birthdayDay - 1);
        int diff = bdayAbs - curAbs;
        if (diff < 0)
            diff += 112;
        return diff;
    }

    /// <summary>
    /// 格式化 NPC 今日聊天与本周送礼额度状态，用于人物卡片顶部一目了然地查看进度。
    /// </summary>
    public static string FormatNpcSocialStatus(NpcProfile npc)
    {
        string talkText = npc.TalkedToToday ? "今日已聊" : "今日未聊";
        int clampedWeek = Math.Clamp(npc.GiftsThisWeek, 0, 2);
        string giftText;
        if (npc.IsBirthdayToday)
        {
            giftText = npc.GiftedToday
                ? "今日生日(已送礼)"
                : "今日生日(可加送礼物)";
        }
        else if (npc.GiftedToday)
        {
            giftText = $"本周送礼 {clampedWeek}/2(今日已送)";
        }
        else if (clampedWeek >= 2)
        {
            giftText = "本周送礼 2/2(已满)";
        }
        else
        {
            giftText = $"本周送礼 {clampedWeek}/2(今日可送)";
        }

        string bdayHint = !npc.IsBirthdayToday && npc.DaysUntilBirthday is >= 1 and <= 7
            ? $" | 距生日{npc.DaysUntilBirthday}天"
            : "";
        return $"{talkText} | {giftText}{bdayHint}";
    }

    private static int SeasonToIndex(string? season) => season?.Trim().ToLowerInvariant() switch
    {
        "spring" => 0,
        "summer" => 1,
        "fall" => 2,
        "winter" => 3,
        _ => -1
    };

    /// <summary>
    /// 挑选最适合日常送出的无冲突礼物，并顺带返回第一个需要提醒避开的慎送高好感物品。
    /// </summary>
    public static GiftMatchItem? PickPreferredGift(NpcProfile npc, out GiftMatchItem? topCautionedGift)
    {
        var allOwned = npc.BackpackGifts
            .Select(g => (Gift: g, InBackpack: true))
            .Concat(npc.StorageGifts.Select(g => (Gift: g, InBackpack: false)))
            .ToList();

        topCautionedGift = allOwned
            .Where(x => x.Gift.IsCautioned)
            .OrderByDescending(x => x.Gift.IsLoved)
            .ThenByDescending(x => x.InBackpack)
            .Select(x => x.Gift)
            .FirstOrDefault();

        return allOwned
            .Where(x => !x.Gift.IsCautioned)
            .OrderByDescending(x => x.Gift.IsLoved)
            .ThenByDescending(x => x.InBackpack)
            .Select(x => x.Gift)
            .FirstOrDefault();
    }

    private void AddDynamicEventTip(List<ProgressiveTip> tips, string triggerKey, bool isSpecial)
    {
        var ev = _guide.GetDynamicEvent(triggerKey);
        if (ev is null)
            return;

        tips.Add(new ProgressiveTip
        {
            Id = ev.Id,
            Tag = isSpecial ? "特别提醒" : "动态",
            Title = ev.Title,
            Level1 = ev.Level1,
            Level2 = ev.Level2,
            Level3 = ev.Level3,
            Priority = ev.Priority,
            IsSpecialAlert = isSpecial
        });
    }

    private static bool IsFestivalOrCriticalMilestone(string id)
    {
        return id is "SP-11" or "SP-13" or "SP-24" or "SU-11" or "SU-20" or "FA-16" or "FA-27" or "WI-08" or "WI-12" or "WI-15" or "WI-25";
    }
}
