using PocketJunimo.AI;
using PocketJunimo.Core;
using Xunit;

namespace PocketJunimo.Tests;

public class LongTermMilestoneTrackerTests
{
    [Fact]
    public void BoilerRoomMinecart_TriggersEarlyWhenLockedAndSilencesWhenUnlocked()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "spring",
            DayOfMonth = 18,
            HasMinecartsUnlocked = false,
            UncompletedBoilerBundles = new List<string> { "铁匠收集包(差1格)" }
        };

        var m = LongTermMilestoneTracker.EvaluatePrimaryMilestone(ctx);
        Assert.NotNull(m);
        Assert.Equal("LONGTERM-MINECART", m!.Id);
        Assert.Contains("现在做什么", m.Level2);
        Assert.Contains("铁匠收集包(差1格)", m.Level3);

        // 解锁矿车后，春18转而提醒温室春季作物留样
        ctx.HasMinecartsUnlocked = true;
        var m2 = LongTermMilestoneTracker.EvaluatePrimaryMilestone(ctx);
        Assert.NotNull(m2);
        Assert.Equal("LONGTERM-GREENHOUSE", m2!.Id);
    }

    [Fact]
    public void Greenhouse_WarnsInSummerForAnimalAndArtisanAndInFallForRemainingPantry()
    {
        var summerCtx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 16,
            HasMinecartsUnlocked = true,
            HasGreenhouseUnlocked = false,
            UncompletedPantryBundles = new List<string> { "动物收集包(差3格)", "工匠收集包(差4格)" }
        };

        var summerM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(summerCtx);
        Assert.NotNull(summerM);
        Assert.Equal("LONGTERM-GREENHOUSE", summerM!.Id);
        Assert.Contains("鸡舍畜棚", summerM.Level2);

        var fallCtx = new DayContextSnapshot
        {
            Year = 1,
            Season = "fall",
            DayOfMonth = 5,
            HasMinecartsUnlocked = true,
            HasGreenhouseUnlocked = false,
            UncompletedPantryBundles = new List<string> { "秋季作物收集包(差1格)" }
        };
        var fallM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(fallCtx);
        Assert.NotNull(fallM);
        Assert.Contains("秋季作物收集包(差1格)", fallM!.Level3);

        // 温室已解锁则不再提示温室
        fallCtx.HasGreenhouseUnlocked = true;
        Assert.Null(LongTermMilestoneTracker.EvaluatePrimaryMilestone(fallCtx));
    }

    [Fact]
    public void OakResinAndBusAndIsland_TriggerOnlyInRightStage()
    {
        // 夏初且矿车已解 -> 橡树树脂
        var oakCtx = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 5, HasMinecartsUnlocked = true };
        var oakM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(oakCtx);
        Assert.Equal("LONGTERM-OAKRESIN", oakM?.Id);

        // 冬季且温室已解、巴士未解 -> 沙漠巴士
        var busCtx = new DayContextSnapshot { Year = 1, Season = "winter", DayOfMonth = 8, HasMinecartsUnlocked = true, HasGreenhouseUnlocked = true, HasBusUnlocked = false };
        var busM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(busCtx);
        Assert.Equal("LONGTERM-BUS", busM?.Id);

        // 社区中心已修完、姜岛船未修 -> 船只修复（绝不对前期剧透）
        var islandCtx = new DayContextSnapshot { Year = 2, Season = "summer", DayOfMonth = 5, IsCommunityCenterComplete = true, HasIslandUnlocked = false };
        var islandM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(islandCtx);
        Assert.Equal("LONGTERM-ISLAND", islandM?.Id);

        // 船也修好后全部静默
        islandCtx.HasIslandUnlocked = true;
        islandCtx.HasGreenhouseUnlocked = true;
        islandCtx.HasBusUnlocked = true;
        Assert.Null(LongTermMilestoneTracker.EvaluatePrimaryMilestone(islandCtx));
    }

    [Fact]
    public void PromptBoundary_IsolatedFromTodayRouteAndInjectedOnlyIntoDecisionTradeoff()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 16,
            TimeOfDay = 700,
            HasMinecartsUnlocked = true,
            HasGreenhouseUnlocked = false,
            UncompletedPantryBundles = new List<string> { "动物收集包(差3格)" }
        };

        string routePrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        string tradeoffPrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.DecisionTradeoff, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());

        Assert.DoesNotContain("【当前长线目标】", routePrompt);
        Assert.Contains("【当前长线目标】", tradeoffPrompt);
        Assert.Contains("鸡舍畜棚", tradeoffPrompt);
    }
}
