using System.Text;
using PelicanPocket.Core;

namespace PelicanPocket.AI;

public enum AiPromptPreset
{
    TodayRoute,
    PriorityAndBundle,
    DecisionTradeoff
}

public static class PromptContextBuilder
{
    public const string SystemPrompt =
        "你是《星露谷物语》1.6 版本的轻量随身参谋。请严格遵守：" +
        "1) 仅基于玩家当前存档状态和 1.6 准确机制给出 3 条以内简短建议，总字数控制在 220 字内；" +
        "2) 规划行动时必须综合当前时间、各区域移动耗时、NPC出门时间窗与镇上商店09:00开门规律，避免让玩家过早空跑或下矿后再长途折返；" +
        "3) 保持克制，不剧透隐藏剧情，不替玩家排死全天行程，输出纯中文短句，不用 Markdown 标题和表格。";

    public static string BuildUserPrompt(
        AiPromptPreset preset,
        DayContextSnapshot ctx,
        IReadOnlyList<ProgressiveTip> dailyTips,
        IReadOnlyList<QuestAdvice> quests,
        IReadOnlyList<NpcProfile> trackedNpcs)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"【当前状态】第{ctx.Year}年 {AdvisorRuleEngine.FormatSeasonZh(ctx.Season)}{ctx.DayOfMonth}日 {AdvisorRuleEngine.FormatTime(ctx.TimeOfDay)}");
        sb.AppendLine($"天气：{AdvisorRuleEngine.FormatWeatherZh(ctx)} | 运势：{AdvisorRuleEngine.FormatLuckLabel(ctx.DailyLuck)} | 位置：{ctx.CurrentLocationName}");
        sb.AppendLine($"金钱：{ctx.Money}g | 体力：{ctx.Stamina}/{ctx.MaxStamina} | 背包空位：{ctx.FreeInventorySlots} | 本季剩 {ctx.DaysLeftInSeason} 天");
        sb.AppendLine($"【出发耗时】{TravelTimeEstimator.BuildCompactSummary(ctx.CurrentLocationInternalName, ctx.HasHorse)}（镇上主要店铺多在09:00开门，餐吧12:00）");

        if (ctx.IsFestivalToday)
            sb.AppendLine($"今日节日：{ctx.FestivalName}");
        if (ctx.IsBooksellerToday)
            sb.AppendLine("今日事件：书商来访");
        if (ctx.IsGreenRainTomorrow)
            sb.AppendLine("明日预警：绿雨（苔藓雨）");

        var topTips = dailyTips.Take(3).ToList();
        if (topTips.Count > 0)
        {
            sb.AppendLine("【本地攻略已命中】");
            foreach (var tip in topTips)
                sb.AppendLine($"- {tip.Title}：{tip.Level2}");
        }

        var activeQuests = quests.Take(3).ToList();
        if (activeQuests.Count > 0)
        {
            sb.AppendLine("【进行中任务】");
            foreach (var q in activeQuests)
            {
                string pin = q.IsPinned ? "[追踪中]" : "";
                string stock = string.IsNullOrWhiteSpace(q.TargetItemName)
                    ? ""
                    : $"（目标:{q.TargetItemName}×{q.RequiredCount}，背包{q.BackpackCount}，仓库{q.TotalOwned - q.BackpackCount}）";
                string npcPart = string.IsNullOrWhiteSpace(q.TargetNpcDisplayName) ? "" : $"，交与:{q.TargetNpcDisplayName}";
                sb.AppendLine($"- {pin}{q.Title}{stock}{npcPart}");
            }
        }

        var focusNpcs = trackedNpcs.Where(n => n.IsTracked || n.IsBirthdayToday).Take(3).ToList();
        if (focusNpcs.Count > 0)
        {
            sb.AppendLine("【关注 NPC】");
            foreach (var npc in focusNpcs)
            {
                string bday = npc.IsBirthdayToday ? "(今日生日)" : "";
                string readyGift = npc.BackpackGifts.FirstOrDefault()?.DisplayName
                    ?? npc.StorageGifts.FirstOrDefault()?.DisplayName
                    ?? "暂无现成礼物";
                string roomHint = npc.FriendshipHearts < 2 ? "，<2心不可进卧室" : "";
                int travelMins = TravelTimeEstimator.EstimateMinutes(ctx.CurrentLocationInternalName, npc.CurrentLocationInternalName, ctx.HasHorse);
                string schedPart = string.IsNullOrWhiteSpace(npc.NextScheduleWindow) ? "" : $"，后续：{npc.NextScheduleWindow}";
                sb.AppendLine($"- {npc.DisplayName}{bday}：现于{npc.CurrentLocationName}(过去约{travelMins}分{roomHint}){schedPart}，可送：{readyGift}");
            }
        }

        sb.AppendLine();
        sb.Append("【请回答】");
        sb.AppendLine(preset switch
        {
            AiPromptPreset.TodayRoute => "结合我此刻位置、剩余时间和状态，给一个轻松顺路的接下来行动建议。",
            AiPromptPreset.PriorityAndBundle => "结合本季剩余天数与当前节点，提醒我近期最不该错过的 1~2 件事。",
            AiPromptPreset.DecisionTradeoff => "结合我手头任务、金钱与体力的取舍，给我一条最省心的策略建议。",
            _ => "给我简短的游玩建议。"
        });

        return sb.ToString();
    }
}
