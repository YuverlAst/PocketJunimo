using PocketJunimo.AI;
using PocketJunimo.Core;
using Xunit;

namespace PocketJunimo.Tests;

public class DailyStrategyPlannerTests
{
    [Fact]
    public void FestivalDay_AddsHard2200BoundaryAndSkipsIndoorNpcs()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 11,
            TimeOfDay = 600,
            IsFestivalToday = true,
            FestivalName = "夏威夷宴会"
        };
        var npcs = new List<NpcProfile>
        {
            new()
            {
                InternalName = "Abigail",
                DisplayName = "阿比盖尔",
                IsTracked = true,
                CanGiftToday = true,
                CanMeetNow = false,
                StorageGifts = new() { new GiftMatchItem { DisplayName = "黄水晶", Count = 1, SourceLabel = "农舍箱子" } }
            }
        };

        var plan = DailyStrategyPlanner.Build(ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), npcs);

        Assert.Contains(plan.HardBoundaries, b => b.Contains("22:00") && b.Contains("严禁安排节后行程"));
        Assert.Empty(plan.AllocatedNpcGifts);
        Assert.Contains(plan.P3SkippedNpcs, s => s.DisplayName == "阿比盖尔");

        string offline = plan.BuildOfflineRouteAdvice(ctx);
        Assert.Contains("夏威夷宴会", offline);
        Assert.Contains("22:00", offline);
    }

    [Fact]
    public void RainySeason_RecommendsAccurateFishingSpotAndNoWateringBoundary()
    {
        var springRain = new DayContextSnapshot { Year = 1, Season = "spring", DayOfMonth = 6, TimeOfDay = 610, IsRaining = true };
        var springPlan = DailyStrategyPlanner.Build(springRain, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains(springPlan.HardBoundaries, b => b.Contains("免浇水"));
        Assert.Contains("鲶鱼", springPlan.BestFishingSpotHint);
        Assert.Contains("河流", springPlan.BestFishingSpotHint);

        var summerRain = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 9, TimeOfDay = 650, IsRaining = true, IsLightning = true };
        var summerPlan = DailyStrategyPlanner.Build(summerRain, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("海滩", summerPlan.BestFishingSpotHint);
        Assert.Contains("鲟鱼", summerPlan.BestFishingSpotHint);

        var winterMarket = new DayContextSnapshot { Year = 1, Season = "winter", DayOfMonth = 15, TimeOfDay = 1600 };
        var winterPlan = DailyStrategyPlanner.Build(winterMarket, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("夜市潜艇", winterPlan.BestFishingSpotHint);
        Assert.Contains("夜市", winterPlan.P1MainAxis);
    }

    [Fact]
    public void SharedGiftStock_AllocatesUniquelyByPriorityAndFallsBackToSecondGift()
    {
        var ctx = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 7, TimeOfDay = 700 };
        var npcs = new List<NpcProfile>
        {
            new()
            {
                InternalName = "Abigail",
                DisplayName = "阿比盖尔",
                IsTracked = true,
                CanGiftToday = true,
                CanMeetNow = true,
                CurrentLocationInternalName = "Town",
                CurrentLocationName = "鹈鹕镇广场",
                StorageGifts = new()
                {
                    new GiftMatchItem { DisplayName = "黄水晶", Count = 1, SourceLabel = "农舍箱子#2" }
                }
            },
            new()
            {
                InternalName = "Penny",
                DisplayName = "潘妮",
                IsTracked = true,
                IsBirthdayToday = true,
                CanGiftToday = true,
                CanMeetNow = true,
                CurrentLocationInternalName = "Town",
                CurrentLocationName = "鹈鹕镇广场",
                StorageGifts = new()
                {
                    new GiftMatchItem { DisplayName = "黄水晶", Count = 1, SourceLabel = "农舍箱子#2" }
                }
            }
        };

        var plan = DailyStrategyPlanner.Build(ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), npcs);

        // 潘妮今日生日优先级更高，唯一拿走黄水晶；阿比盖尔自动转入 P3 跳过，绝不超库存分配
        Assert.Single(plan.AllocatedNpcGifts);
        Assert.Equal("潘妮", plan.AllocatedNpcGifts[0].Npc.DisplayName);
        Assert.Contains(plan.P3SkippedNpcs, s => s.DisplayName == "阿比盖尔" && s.Reason.Contains("库存"));

        // 若阿比盖尔有第二个无冲突礼物，则自动改配第二个
        npcs[0].StorageGifts.Add(new GiftMatchItem { DisplayName = "南瓜", Count = 2, IsLoved = true, SourceLabel = "农舍箱子#1" });
        var plan2 = DailyStrategyPlanner.Build(ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), npcs);
        Assert.Equal(2, plan2.AllocatedNpcGifts.Count);
        Assert.Contains(plan2.AllocatedNpcGifts, a => a.Npc.DisplayName == "潘妮" && a.Gift.DisplayName == "黄水晶");
        Assert.Contains(plan2.AllocatedNpcGifts, a => a.Npc.DisplayName == "阿比盖尔" && a.Gift.DisplayName == "南瓜");
    }

    [Fact]
    public void StageFocusAndDeadlines_DistinguishYear1VsYear2AndJojaRoute()
    {
        var y1Spring = new DayContextSnapshot { Year = 1, Season = "spring", DayOfMonth = 10, TimeOfDay = 600 };
        var p1 = DailyStrategyPlanner.Build(y1Spring, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("草莓", p1.SeasonStageFocus);
        Assert.Contains("扩背包", p1.SeasonStageFocus);

        var y2Spring = new DayContextSnapshot { Year = 2, Season = "spring", DayOfMonth = 10, TimeOfDay = 600 };
        var p2 = DailyStrategyPlanner.Build(y2Spring, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.DoesNotContain("扩背包", p2.SeasonStageFocus);

        var y1Summer14 = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 14, TimeOfDay = 600 };
        var pSummer = DailyStrategyPlanner.Build(y1Summer14, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains(pSummer.PlantingDeadlineNotes, n => n.Contains("蓝莓") && n.Contains("夏15日"));

        var jojaCtx = new DayContextSnapshot
        {
            Year = 1,
            Season = "fall",
            DayOfMonth = 5,
            TimeOfDay = 600,
            IsJojaRoute = true,
            MissingBundleItemIds = new HashSet<string> { "24" },
            ReadyBundleItems = new List<BundleExtractItem> { new() { DisplayName = "防风草", RequiredCount = 1 } }
        };
        var jojaPlan = DailyStrategyPlanner.Build(jojaCtx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.DoesNotContain(jojaPlan.P2OnTheWay, x => x.Contains("社区中心"));

        string prioPrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.PriorityAndBundle, jojaCtx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.DoesNotContain("【献祭缺口】", prioPrompt);

        // 任何季节阶段侧重都不得假设玩家已在做某事（禁用“继续”）
        foreach (string s in new[] { "spring", "summer", "fall", "winter" })
        {
            foreach (int d in new[] { 5, 13, 16, 24 })
            {
                string focus = DailyStrategyPlanner.BuildSeasonStageFocus(1, s, d, false);
                Assert.DoesNotContain("继续", focus);
            }
        }
        Assert.Contains("严禁假设玩家已经在做输入未提及的事", PromptContextBuilder.SystemPrompt);
    }

    [Fact]
    public void BuildWinterHayWarning_CalculatesExactDeficitAndInjectsIntoPrompts()
    {
        // 没养动物绝不空提醒
        var noAnimals = new DayContextSnapshot { Season = "fall", DayOfMonth = 20, FarmAnimalCount = 0, HayCapacity = 0, HayInSilos = 0 };
        Assert.Equal("", DailyStrategyPlanner.BuildWinterHayWarning(noAnimals));

        // 秋 20 日养 4 只动物、无筒仓 -> 紧急提醒建筒仓割草
        var noSilo = new DayContextSnapshot { Season = "fall", DayOfMonth = 20, FarmAnimalCount = 4, HayCapacity = 0, HayInSilos = 0 };
        string noSiloWarn = DailyStrategyPlanner.BuildWinterHayWarning(noSilo);
        Assert.Contains("尚无筒仓", noSiloWarn);
        Assert.Contains("112干草", noSiloWarn);

        // 秋 20 日养 4 只动物、筒仓 30 + 仓库 10 = 40 < 112 -> 精确算差 72，并喂进近期防错过与资源取舍 Prompt
        var shortFall = new DayContextSnapshot { Season = "fall", DayOfMonth = 20, FarmAnimalCount = 4, HayCapacity = 240, HayInSilos = 30, HayInStorage = 10 };
        string fallWarn = DailyStrategyPlanner.BuildWinterHayWarning(shortFall);
        Assert.Contains("差72", fallWarn);

        string prioPrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.PriorityAndBundle, shortFall, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        string tradePrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.DecisionTradeoff, shortFall, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("【动物过冬储粮】", prioPrompt);
        Assert.Contains("【动物过冬储粮】", tradePrompt);

        // 干草已够过冬（120 >= 112）-> 自动静默
        var enoughFall = new DayContextSnapshot { Season = "fall", DayOfMonth = 20, FarmAnimalCount = 4, HayCapacity = 240, HayInSilos = 120 };
        Assert.Equal("", DailyStrategyPlanner.BuildWinterHayWarning(enoughFall));

        // 冬季第 10 日（剩 19 天）养 4 只动物需 76 干草，现存 20 -> 提示差 56 并提醒玛妮与加热器
        var shortWinter = new DayContextSnapshot { Season = "winter", DayOfMonth = 10, FarmAnimalCount = 4, HayCapacity = 240, HayInSilos = 20 };
        string winterWarn = DailyStrategyPlanner.BuildWinterHayWarning(shortWinter);
        Assert.Contains("差56", winterWarn);
        Assert.Contains("加热器", winterWarn);
    }

    [Fact]
    public void BuildBestFishingSpotHint_DoesNotRecommendWoodskipWhenAlreadyOwnedOrDonated()
    {
        // 秋晴天：献祭缺木跃鱼(734)且箱子里没有 -> 提示可去秘密森林补钓木跃鱼
        var needWoodskip = new DayContextSnapshot
        {
            Season = "fall",
            DayOfMonth = 12,
            MissingBundleItemIds = new HashSet<string> { "734" },
            OwnedItemIds = new HashSet<string>()
        };
        Assert.Contains("木跃鱼", DailyStrategyPlanner.BuildBestFishingSpotHint(needWoodskip, isWetWeather: false));

        // 箱子里已有木跃鱼(734) -> 绝不再推荐去秘密森林钓木跃鱼
        var ownedWoodskip = new DayContextSnapshot
        {
            Season = "fall",
            DayOfMonth = 12,
            MissingBundleItemIds = new HashSet<string> { "734" },
            OwnedItemIds = new HashSet<string> { "734" }
        };
        string ownedHint = DailyStrategyPlanner.BuildBestFishingSpotHint(ownedWoodskip, isWetWeather: false);
        Assert.DoesNotContain("木跃鱼", ownedHint);
        Assert.DoesNotContain("秘密森林", ownedHint);
    }

    [Fact]
    public void SpiritsEveFestival_ProvidesExact2200WindowAndBlocksTownBeforeStart()
    {
        var spiritsEve = new DayContextSnapshot
        {
            Year = 1,
            Season = "fall",
            DayOfMonth = 27,
            TimeOfDay = 1420,
            IsFestivalToday = true,
            FestivalName = "万灵节"
        };

        var plan = DailyStrategyPlanner.Build(spiritsEve, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains(plan.HardBoundaries, b => b.Contains("22:00-23:50") && b.Contains("鹈鹕镇广场") && b.Contains("封锁布置"));
        Assert.Contains(plan.P0MustDo, p => p.Contains("22:00-23:50") && p.Contains("万灵节"));

        // 14:20 万灵节开放前，镇广场与镇上拖车均不可进入
        var unlocks = new WorldUnlockFlags { FestivalLockedVenue = "Town", FestivalStartTime = 2200 };
        var townAt1420 = LocationAccessEvaluator.EvaluateLocationAccess("Town", 1420, 27, false, 5, unlocks);
        var trailerAt1420 = LocationAccessEvaluator.EvaluateLocationAccess("Trailer", 1420, 27, false, 5, unlocks);
        var mountainAt1420 = LocationAccessEvaluator.EvaluateLocationAccess("Mountain", 1420, 27, false, 5, unlocks);

        Assert.False(townAt1420.CanEnter);
        Assert.Contains("22:00后开放", townAt1420.BlockReason);
        Assert.False(trailerAt1420.CanEnter);
        Assert.True(mountainAt1420.CanEnter);
    }

    [Fact]
    public void ProgressionActions_ConnectDay1PlantingRainWateringCanAndBackpackToTodayRoute()
    {
        // 1. 夏 1 换季首日 -> 今日顺路动线主轴与 P0 均指向买种播种
        var summerDay1 = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 1, TimeOfDay = 600, Money = 5000 };
        var d1Plan = DailyStrategyPlanner.Build(summerDay1, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("蓝莓", d1Plan.ProgressionAction);
        Assert.Contains("夏1日", d1Plan.P1MainAxis);
        Assert.Contains("蓝莓", d1Plan.BuildOfflineRouteAdvice(summerDay1));

        // 2. 明日下雨 + 普通水壶 + 资金够 2000g -> 今日浇完水去克林特无损升级水壶
        var rainTomorrow = new DayContextSnapshot
        {
            Year = 1,
            Season = "spring",
            DayOfMonth = 16,
            TimeOfDay = 800,
            Money = 2500,
            IsRainingTomorrow = true,
            WateringCanUpgradeLevel = 0,
            IsToolBeingUpgraded = false
        };
        var wcPlan = DailyStrategyPlanner.Build(rainTomorrow, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("明日下雨", wcPlan.ProgressionAction);
        Assert.Contains("克林特", wcPlan.ProgressionAction);
        string prioPrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.PriorityAndBundle, rainTomorrow, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("【明日雨天升级窗口】", prioPrompt);

        // 3. 12 格背包且资金够 2000g（非周三）-> 注入今日动线与基建进度摘要
        var bag12 = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 4, // 周四，皮埃尔开门
            TimeOfDay = 800,
            Money = 2200,
            MaxInventorySlots = 12,
            DeepestMineLevel = 45,
            FarmingLevel = 5,
            FarmSprinklerCount = 0,
            HighestCoopTier = 0,
            HighestBarnTier = 0
        };
        var bagPlan = DailyStrategyPlanner.Build(bag12, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("24 格背包", bagPlan.ProgressionAction);
        string routePrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.TodayRoute, bag12, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        string tradePrompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.DecisionTradeoff, bag12, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        Assert.Contains("24 格背包", routePrompt);
        Assert.Contains("【当前基建进度】", tradePrompt);
        Assert.Contains("背包12格", tradePrompt);
        Assert.Contains("矿井最深45层", tradePrompt);
        Assert.Contains("无鸡舍/无畜棚", tradePrompt);
    }
}
