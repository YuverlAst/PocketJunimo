using PocketJunimo.AI;
using PocketJunimo.Core;
using Xunit;

namespace PocketJunimo.Tests;

public class LongTermMilestoneTrackerTests
{
    [Fact]
    public void BoilerRoomMinecart_TriggersEarlyWhenLockedAndDoesNotShadowLateSpringCrops()
    {
        // 春 15 未解锁矿车 -> 优先提示矿车
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "spring",
            DayOfMonth = 15,
            HasMinecartsUnlocked = false,
            DeepestMineLevel = 35,
            UncompletedBoilerBundles = new List<string> { "铁匠收集包(差1格)" }
        };

        var m = LongTermMilestoneTracker.EvaluatePrimaryMilestone(ctx);
        Assert.NotNull(m);
        Assert.Equal("LONGTERM-MINECART", m!.Id);
        Assert.Contains("现在做什么", m.Level2);
        Assert.Contains("35 层", m.Level3);
        Assert.Contains("铁匠收集包(差1格)", m.Level3);

        // 春 18~28 限时春作物防错过，即使矿车未解锁也绝不被矿车遮挡
        ctx.DayOfMonth = 20;
        var mLateSpring = LongTermMilestoneTracker.EvaluatePrimaryMilestone(ctx);
        Assert.NotNull(mLateSpring);
        Assert.Equal("LONGTERM-GREENHOUSE", mLateSpring!.Id);
        Assert.Contains("防风草", mLateSpring.Level2);
    }

    [Fact]
    public void Backpack12SlotsAndQualitySprinklers_TriggerPrioritizedProgressionTips()
    {
        // 12 格背包且资金已够 2000g（非春11~13草莓备战期）-> 强推扩 24 格背包
        var bagCtx = new DayContextSnapshot
        {
            Year = 1,
            Season = "spring",
            DayOfMonth = 15,
            Money = 2400,
            MaxInventorySlots = 12
        };
        var bagM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(bagCtx);
        Assert.NotNull(bagM);
        Assert.Equal("LONGTERM-BACKPACK", bagM!.Id);
        Assert.Contains("24 格背包", bagM.Title);

        // 春 12 复活节前资金 < 3000g 时不抢草莓预算
        bagCtx.DayOfMonth = 12;
        var preFestM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(bagCtx);
        Assert.True(preFestM is null || preFestM.Id != "LONGTERM-BACKPACK");

        // 耕种满 6 级、农场 0 洒水器 -> 提醒铺优质洒水器解放双手
        var sprCtx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 10,
            MaxInventorySlots = 24,
            FarmingLevel = 6,
            FarmSprinklerCount = 0,
            DeepestMineLevel = 65
        };
        var sprM = LongTermMilestoneTracker.EvaluatePrimaryMilestone(sprCtx);
        Assert.NotNull(sprM);
        Assert.Equal("LONGTERM-SPRINKLERS", sprM!.Id);
        Assert.Contains("优质洒水器", sprM.Title);
        Assert.Contains("65 层", sprM.Level3);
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
