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
        "1) 所有回答必须服从【今日主轴】，保持建议一致不自相矛盾；" +
        "2) 只回答【本次聚焦】指定维度，严禁把其他维度的套话重复塞进来；" +
        "3) 输出 2~3 条极简中文短句，总字数控制在 170 字以内，条与条之间仅用单个换行，禁止空行、禁止 Markdown 星号/标题/表格，不剧透隐藏剧情。";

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

        sb.AppendLine($"【今日主轴】{mainAxis}");
        sb.AppendLine($"【当前状态】第{ctx.Year}年 {AdvisorRuleEngine.FormatSeasonZh(ctx.Season)}{ctx.DayOfMonth}日 {AdvisorRuleEngine.FormatTime(ctx.TimeOfDay)} | 位置：{ctx.CurrentLocationName} | 本季剩{ctx.DaysLeftInSeason}天");
        sb.AppendLine($"天气：{AdvisorRuleEngine.FormatWeatherZh(ctx)} | 运势：{AdvisorRuleEngine.FormatLuckLabel(ctx.DailyLuck)} | 金钱：{ctx.Money}g | 体力：{ctx.Stamina}/{ctx.MaxStamina} | 背包空位：{ctx.FreeInventorySlots}");

        if (preset == AiPromptPreset.TodayRoute)
        {
            sb.AppendLine($"【出发耗时】{TravelTimeEstimator.BuildCompactSummary(ctx.CurrentLocationInternalName, ctx.HasHorse)}（镇上店铺多09:00开门，餐吧12:00）");
            AppendSpecialDayFlags(sb, ctx);
            AppendFocusNpcs(sb, ctx, trackedNpcs, includeSchedule: true);
            AppendTopQuests(sb, quests, maxCount: 2);
            sb.AppendLine("【本次聚焦：今日顺路动线】请严格按时间先后给 2~3 步顺路安排（现在 -> 09:00后 -> 收尾），围绕今日主轴并避免过早空跑或长途折返。若有多位可送礼的关注 NPC，优先把同方向或同时段（如镇广场/煤矿森林/罗宾家沿线/晚上餐吧）的人串在同一步顺路送完，并在出门前一句提醒从箱子顺手揣哪些礼物；确实反方向的再简短跳过。只讲路线与时机。");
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
            if (ctx.MissingBundleItemIds.Count > 0)
                sb.AppendLine($"【献祭缺口】社区中心当前仍缺 {ctx.MissingBundleItemIds.Count} 项献祭物。");

            sb.AppendLine("【本次聚焦：近期防错过】严禁重复讲今日常规下矿或路线！只提 2~3 件今日特别事件、未来7天内将到来的节日/换季节点或本季限定易漏项（标清剩几天）。");
        }
        else // DecisionTradeoff
        {
            AppendTopQuests(sb, quests, maxCount: 3);
            AppendFocusNpcs(sb, ctx, trackedNpcs, includeSchedule: false);
            sb.AppendLine("【本次聚焦：资源与任务取舍】严禁重复讲走路路线！只围绕当前金钱、体力、背包空位和追踪中任务的库存差额，给 2 条明确的「先做/先放/钱怎么留」取舍建议。");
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

    private static void AppendTopQuests(StringBuilder sb, IReadOnlyList<QuestAdvice> quests, int maxCount)
    {
        var activeQuests = quests.Take(maxCount).ToList();
        if (activeQuests.Count == 0)
            return;

        sb.AppendLine("【进行中任务】");
        foreach (var q in activeQuests)
        {
            string pin = q.IsPinned ? "[追踪中]" : "";
            string stock = string.IsNullOrWhiteSpace(q.TargetItemName)
                ? ""
                : $"（目标:{q.TargetItemName}x{q.RequiredCount}，背包{q.BackpackCount}，仓库{q.TotalOwned - q.BackpackCount}）";
            string npcPart = string.IsNullOrWhiteSpace(q.TargetNpcDisplayName) ? "" : $"，交与:{q.TargetNpcDisplayName}";
            sb.AppendLine($"- {pin}{q.Title}{stock}{npcPart}");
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
            .ThenByDescending(n => n.HasOwnedLovedGift)
            .ThenByDescending(n => n.BackpackGifts.Count > 0 || n.StorageGifts.Count > 0)
            .Take(6)
            .ToList();
        if (focusNpcs.Count == 0)
            return;

        sb.AppendLine($"【今日可送礼的关注 NPC（共{focusNpcs.Count}人）】");
        foreach (var npc in focusNpcs)
        {
            string bday = npc.IsBirthdayToday ? "(今日生日)" : "";
            var bpGift = npc.BackpackGifts.FirstOrDefault();
            var stGift = npc.StorageGifts.FirstOrDefault();
            string readyGift = bpGift is not null
                ? $"{bpGift.DisplayName}(背包)"
                : (stGift is not null ? $"{stGift.DisplayName}({stGift.SourceLabel})" : "暂无现成礼物");

            if (includeSchedule)
            {
                string roomHint = npc.FriendshipHearts < 2 ? "，<2心不可进卧室" : "";
                int travelMins = TravelTimeEstimator.EstimateMinutes(ctx.CurrentLocationInternalName, npc.CurrentLocationInternalName, ctx.HasHorse);
                string schedPart = string.IsNullOrWhiteSpace(npc.NextScheduleWindow) ? "" : $"，后续:{npc.NextScheduleWindow}";
                sb.AppendLine($"- {npc.DisplayName}{bday}：现于{npc.CurrentLocationName}(约{travelMins}分{roomHint}){schedPart}，可送:{readyGift}");
            }
            else
            {
                sb.AppendLine($"- {npc.DisplayName}{bday}：可送:{readyGift}");
            }
        }
    }
}
