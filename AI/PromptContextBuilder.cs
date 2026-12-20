using System.Text;
using PocketJunimo.Core;

namespace PocketJunimo.AI;

public enum AiPromptPreset
{
    TodayRoute,
    PriorityAndBundle,
    DecisionTradeoff
}

public static class PromptContextBuilder
{
    public const string SystemPrompt =
        "你是《星露谷物语》1.6 轻量随身参谋。必须严格遵守：" +
        "1) 服从【今日主轴】，建议一致不矛盾；" +
        "2) 兼顾长远性价比：每人每周送礼2次(周日重置，生日可额外+1且8倍好感)，绝不把标有献祭缺/未捐博物馆/技能书/任务用/稀有贵重/贵重独苗的物品当普通日常礼送掉；" +
        "3) 只答【本次聚焦】维度，不塞无关套话；" +
        "4) 输出 2~4 条极简中文短句，总字数 ≤180 字，条间单换行，禁空行/Markdown/剧透。";

    public static string BuildUserPrompt(
        AiPromptPreset preset,
        DayContextSnapshot ctx,
        IReadOnlyList<ProgressiveTip> dailyTips,
        IReadOnlyList<QuestAdvice> quests,
        IReadOnlyList<NpcProfile> trackedNpcs)
    {
        var sb = new StringBuilder();

        // 统一今日主轴：保证三个按钮的建议围绕同一核心节奏展开，互不打架
        var mainActivity = dailyTips.FirstOrDefault(t => t.Id.StartsWith("ACT-", StringComparison.OrdinalIgnoreCase));
        string mainAxis = mainActivity is not null
            ? $"{mainActivity.Title}（{mainActivity.Level1}）"
            : $"{AdvisorRuleEngine.FormatWeatherZh(ctx)}/{AdvisorRuleEngine.FormatLuckLabel(ctx.DailyLuck)}";

        string dayOfWeek = AdvisorRuleEngine.FormatDayOfWeekZh(ctx.DayOfMonth);
        sb.AppendLine($"【今日主轴】{mainAxis}");
        sb.AppendLine($"【当前状态】第{ctx.Year}年 {AdvisorRuleEngine.FormatSeasonZh(ctx.Season)}{ctx.DayOfMonth}日({dayOfWeek}) {AdvisorRuleEngine.FormatTime(ctx.TimeOfDay)} | 位置：{ctx.CurrentLocationName} | 本季剩{ctx.DaysLeftInSeason}天");
        sb.AppendLine($"天气：{AdvisorRuleEngine.FormatWeatherZh(ctx)} | 运势：{AdvisorRuleEngine.FormatLuckLabel(ctx.DailyLuck)} | 金钱：{ctx.Money}g | 体力：{ctx.Stamina}/{ctx.MaxStamina} | 背包空位：{ctx.FreeInventorySlots}");

        if (preset == AiPromptPreset.TodayRoute)
        {
            sb.AppendLine($"【出发耗时】{TravelTimeEstimator.BuildCompactSummary(ctx.CurrentLocationInternalName, ctx.HasHorse)}（镇上店铺多09:00开门，餐吧12:00）");
            AppendSpecialDayFlags(sb, ctx);
            AppendFocusNpcs(sb, ctx, trackedNpcs, includeSchedule: true);
            AppendTopQuests(sb, quests, maxCount: 2);
            sb.AppendLine("【本次聚焦：今日顺路动线】请输出 2~4 步，每步必须以具体游戏参考时间开头（如 08:00 / 09:40），围绕今日主轴避免空跑折返。硬规矩：1) 拿礼因果闭环：只有后续步骤明确安排了去见某人送礼，第一步才提从哪个箱子带他的礼物，且送礼步必须写清「时间+地点+送谁什么」；若决定不送礼严禁提前叫玩家多带礼物占背包；2) 严禁安排去标有[当前不可见]或[今日全程不可见]的 NPC（必须等其标注的最早可遇时间，此前切勿安排或跳过）；3) 周初不顺路可跳过，周五/周六优先补满，用无冲突日常礼串送同方向 NPC 并避开慎送品。");
        }
        else if (preset == AiPromptPreset.PriorityAndBundle)
        {
            AppendSpecialDayFlags(sb, ctx);
            var nonActTips = dailyTips.Where(t => !t.Id.StartsWith("ACT-", StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
            if (nonActTips.Count > 0)
            {
                sb.AppendLine("【今日特别节点】");
                foreach (var tip in nonActTips)
                    sb.AppendLine($"- {tip.Title}：{tip.Level2}");
            }
            if (ctx.UpcomingMilestoneNotes.Count > 0)
            {
                sb.AppendLine("【未来7天即将到来】");
                foreach (string note in ctx.UpcomingMilestoneNotes)
                    sb.AppendLine($"- {note}");
            }
            AppendUpcomingTrackedBirthdaysAndReset(sb, ctx, trackedNpcs);
            if (ctx.MissingBundleItemIds.Count > 0)
                sb.AppendLine($"【献祭缺口】社区中心当前仍缺 {ctx.MissingBundleItemIds.Count} 项献祭物。");

            sb.AppendLine("【本次聚焦：近期防错过】严禁重复讲今日常规下矿或路线！只提 2~3 件今日特别事件、未来7天内节日/换季/关注NPC生日（提醒提前留最爱）或周六送礼额度临近重置项，标清剩几天。");
        }
        else // DecisionTradeoff
        {
            AppendTopQuests(sb, quests, maxCount: 3);
            AppendFocusNpcs(sb, ctx, trackedNpcs, includeSchedule: false);
            sb.AppendLine("【本次聚焦：资源与任务取舍】严禁重复讲走路路线！从长远性价比出发，结合金钱、体力、慎送物品保护、送礼额度与近期生日，给 2~3 条明确的「先做/留着别送/钱怎么留」取舍建议。");
        }

        return sb.ToString();
    }

    private static void AppendSpecialDayFlags(StringBuilder sb, DayContextSnapshot ctx)
    {
        var flags = new List<string>();
        if (ctx.IsFestivalToday) flags.Add($"今日节日:{ctx.FestivalName}");
        if (ctx.IsBooksellerToday) flags.Add("今日书商来访");
        if (ctx.IsTravelingCartToday) flags.Add("今日猪车(煤矿森林)");
        if (ctx.IsGreenRainTomorrow) flags.Add("明日预警:绿雨");
        if (flags.Count > 0)
            sb.AppendLine($"【特殊日】{string.Join(" | ", flags)}");
    }

    private static void AppendUpcomingTrackedBirthdaysAndReset(
        StringBuilder sb,
        DayContextSnapshot ctx,
        IReadOnlyList<NpcProfile> trackedNpcs)
    {
        var upcomingBirthdays = trackedNpcs
            .Where(n => (n.IsTracked || n.IsBirthdayToday) && (n.IsBirthdayToday || n.DaysUntilBirthday is >= 0 and <= 7))
            .OrderBy(n => n.IsBirthdayToday ? 0 : n.DaysUntilBirthday)
            .Take(4)
            .Select(n => n.IsBirthdayToday || n.DaysUntilBirthday == 0
                ? $"{n.DisplayName}(今日生日)"
                : $"{n.DisplayName}({n.DaysUntilBirthday}天后)")
            .ToList();
        if (upcomingBirthdays.Count > 0)
            sb.AppendLine($"【近期关注生日】{string.Join("、", upcomingBirthdays)}");

        // 星露谷每周日重置送礼次数，周六提醒本周还没送满 2 次的关注 NPC
        if (ctx.DayOfMonth % 7 == 6)
        {
            var remaining = trackedNpcs
                .Where(n => n.IsTracked && n.GiftsThisWeek < 2)
                .Take(4)
                .Select(n => $"{n.DisplayName}({n.GiftsThisWeek}/2)")
                .ToList();
            if (remaining.Count > 0)
                sb.AppendLine($"【明日周日重置送礼】本周未满：{string.Join("、", remaining)}");
        }
    }

    private static void AppendTopQuests(StringBuilder sb, IReadOnlyList<QuestAdvice> quests, int maxCount)
    {
        var activeQuests = quests.Take(maxCount).ToList();
        if (activeQuests.Count == 0)
            return;

        sb.AppendLine("【进行中任务】");
        foreach (var q in activeQuests)
        {
            string pin = q.IsPinned ? "[追踪中]" : "";
            string bundleTag = q.NeededForBundle ? "[献祭缺]" : "";
            string stock = string.IsNullOrWhiteSpace(q.TargetItemName)
                ? ""
                : $"（目标:{q.TargetItemName}x{q.RequiredCount}，背包{q.BackpackCount}，仓库{q.TotalOwned - q.BackpackCount}）";
            string npcPart = string.IsNullOrWhiteSpace(q.TargetNpcDisplayName) ? "" : $"，交与:{q.TargetNpcDisplayName}";
            sb.AppendLine($"- {pin}{bundleTag}{q.Title}{stock}{npcPart}");
        }
    }

    private static void AppendFocusNpcs(
        StringBuilder sb,
        DayContextSnapshot ctx,
        IReadOnlyList<NpcProfile> trackedNpcs,
        bool includeSchedule)
    {
        // 自动过滤今天已送过或本周已满 2 次的 NPC（今日生日除外），最多纳入 6 位便于多 NPC 顺路串联
        var focusNpcs = trackedNpcs
            .Where(n => (n.IsTracked || n.IsBirthdayToday) && (n.CanGiftToday || n.IsBirthdayToday))
            .OrderByDescending(n => n.IsBirthdayToday)
            .ThenByDescending(n => n.HasSafeOwnedGift && n.HasOwnedLovedGift)
            .ThenByDescending(n => n.HasSafeOwnedGift)
            .ThenBy(n => n.GiftsThisWeek)
            .Take(6)
            .ToList();
        if (focusNpcs.Count == 0)
            return;

        sb.AppendLine($"【今日可送礼的关注 NPC（共{focusNpcs.Count}人）】");
        foreach (var npc in focusNpcs)
        {
            string bday = npc.IsBirthdayToday
                ? "(今日生日)"
                : (npc.DaysUntilBirthday is > 0 and <= 7 ? $"({npc.DaysUntilBirthday}天后生日)" : "");

            var preferred = AdvisorRuleEngine.PickPreferredGift(npc, out var cautioned);
            string readyGift;
            if (preferred is not null)
            {
                string src = string.IsNullOrWhiteSpace(preferred.SourceLabel) ? "背包" : preferred.SourceLabel;
                string loveTag = preferred.IsLoved ? "最爱," : "";
                readyGift = $"{preferred.DisplayName}({loveTag}{src})";
                if (cautioned is not null)
                    readyGift += $" [慎送:{cautioned.DisplayName}-{cautioned.CautionReason}]";
            }
            else if (cautioned is not null)
            {
                string src = string.IsNullOrWhiteSpace(cautioned.SourceLabel) ? "背包" : cautioned.SourceLabel;
                readyGift = $"暂无日常礼(仅有慎送:{cautioned.DisplayName}-{cautioned.CautionReason},{src})";
            }
            else
            {
                readyGift = "暂无现成礼物";
            }

            string weekQuota = npc.IsBirthdayToday
                ? "生日可加送"
                : $"本周{Math.Min(npc.GiftsThisWeek, 2)}/2";
            if (includeSchedule)
            {
                if (!npc.CanMeetNow)
                {
                    if (npc.IsUnreachableToday)
                    {
                        sb.AppendLine($"- {npc.DisplayName}{bday}({weekQuota})：[今日全程不可见({npc.AccessBlockReason})，直接跳过]");
                    }
                    else
                    {
                        string meetInfo = string.IsNullOrWhiteSpace(npc.EarliestMeetHint)
                            ? "暂不可见"
                            : npc.EarliestMeetHint;
                        // 故意不写当前被锁室内地点与开门时间，防止小模型惯性脑补“开门后就能进卧室”
                        sb.AppendLine($"- {npc.DisplayName}{bday}({weekQuota})：[当前不可见({npc.AccessBlockReason})，最早{meetInfo}，此前切勿安排]，可送:{readyGift}");
                    }
                }
                else
                {
                    string roomHint = npc.FriendshipHearts < 2 ? "，<2心不可进卧室" : "";
                    int travelMins = TravelTimeEstimator.EstimateMinutes(ctx.CurrentLocationInternalName, npc.CurrentLocationInternalName, ctx.HasHorse);
                    string distText = travelMins <= 0 ? "同区域" : $"约{travelMins}分";
                    string schedPart = string.IsNullOrWhiteSpace(npc.NextScheduleWindow) ? "" : $"，后续:{npc.NextScheduleWindow}";
                    sb.AppendLine($"- {npc.DisplayName}{bday}({weekQuota})：现于{npc.CurrentLocationName}({distText}{roomHint}){schedPart}，可送:{readyGift}");
                }
            }
            else
            {
                sb.AppendLine($"- {npc.DisplayName}{bday}({npc.FriendshipHearts}心,{weekQuota})：可送:{readyGift}");
            }
        }
    }
}
