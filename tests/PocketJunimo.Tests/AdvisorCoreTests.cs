using System.Net;
using System.Text;
using PocketJunimo.AI;
using PocketJunimo.Config;
using PocketJunimo.Core;
using PocketJunimo.Knowledge;
using Xunit;

namespace PocketJunimo.Tests;

public sealed class AdvisorCoreTests
{
    private static string GuideJsonPath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "assets", "guide-1.6.zh.json"));

    [Fact]
    public void GuideRepository_LoadsVerified16GuideAndResolvesQualifiedIds()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);

        Assert.Equal("1.6.15", repo.Version);
        Assert.True(repo.AllItems.Count >= 13);

        var catfish = repo.FindItemGuide("(O)143");
        Assert.NotNull(catfish);
        Assert.Equal("鲶鱼", catfish!.NameZh);
        Assert.False(string.IsNullOrWhiteSpace(catfish.Level1));
        Assert.False(string.IsNullOrWhiteSpace(catfish.Level2));
        Assert.False(string.IsNullOrWhiteSpace(catfish.Level3));

        var walleyeByName = repo.FindItemGuide(null, "大眼鱼");
        Assert.NotNull(walleyeByName);
        Assert.Equal("140", walleyeByName!.ItemId);

        Assert.NotNull(repo.GetDynamicEvent("GreenRainToday"));
        Assert.NotNull(repo.GetDynamicEvent("BooksellerToday"));
    }

    [Fact]
    public void GuideRepository_StoryQuestsHaveDistinctNonEmptyProgressiveTiers()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);
        Assert.True(repo.AllQuestGuides.Count >= 20);

        var shorts = repo.FindQuestGuide(null, "镇长的“短裤”");
        Assert.NotNull(shorts);
        Assert.Contains("牧场", shorts!.Level1);
        Assert.Contains("玛妮", shorts.Level2);
        Assert.Contains("2 心", shorts.Level2);
        Assert.Contains("750g", shorts.Level3);

        foreach (var q in repo.AllQuestGuides)
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Level1));
            Assert.False(string.IsNullOrWhiteSpace(q.Level2));
            Assert.NotEqual(q.Level1, q.Level2);
            Assert.NotEqual(q.Level2, q.Level3);
            Assert.DoesNotContain("AI", q.Level3, StringComparison.OrdinalIgnoreCase);
        }

        // 未收录纯文本任务没有 L2/L3 时，MaxRevealLevel 应自动收缩为 1，不空转
        var singleTier = new QuestAdvice { HintLevel1 = "仅有一层描述", HintLevel2 = "", HintLevel3 = "" };
        Assert.Equal(1, singleTier.MaxRevealLevel);
    }

    [Fact]
    public void OrderMorningFocusNpcs_PrioritizesBirthdayThenGiftReadyThenRotatesByDay()
    {
        var penny = new NpcProfile { InternalName = "Penny", IsTracked = true, CanGiftToday = true };
        var abigail = new NpcProfile
        {
            InternalName = "Abigail",
            IsTracked = true,
            CanGiftToday = true,
            BackpackGifts = new List<GiftMatchItem> { new() { DisplayName = "紫水晶", IsLoved = true } }
        };
        var haley = new NpcProfile { InternalName = "Haley", IsTracked = true, IsBirthdayToday = true };

        // 1. 寿星永远第一，其次是可送最爱礼物
        var ordered = AdvisorRuleEngine.OrderMorningFocusNpcs(new[] { penny, abigail, haley }, dayOfMonth: 7, year: 1);
        Assert.Equal("Haley", ordered[0].InternalName);
        Assert.Equal("Abigail", ordered[1].InternalName);
        Assert.Equal("Penny", ordered[2].InternalName);

        // 2. 平等优先级下，不同日期会轮换展示不同关注人物
        var n1 = new NpcProfile { InternalName = "Penny", IsTracked = true, CanGiftToday = false };
        var n2 = new NpcProfile { InternalName = "Leah", IsTracked = true, CanGiftToday = false };
        var day1 = AdvisorRuleEngine.OrderMorningFocusNpcs(new[] { n1, n2 }, dayOfMonth: 1, year: 1);
        var day2 = AdvisorRuleEngine.OrderMorningFocusNpcs(new[] { n1, n2 }, dayOfMonth: 2, year: 1);
        Assert.NotEqual(day1[0].InternalName, day2[0].InternalName);
    }

    [Fact]
    public void AiProviderPresets_UsesCurrent2026ActiveDefaultModels()
    {
        var gemini = AiProviderPresets.Resolve(new SimpleAiSettings { AiProvider = "Gemini", AiModel = "" });
        var deepseek = AiProviderPresets.Resolve(new SimpleAiSettings { AiProvider = "DeepSeek", AiModel = "" });
        var openai = AiProviderPresets.Resolve(new SimpleAiSettings { AiProvider = "OpenAI", AiModel = "" });
        var claude = AiProviderPresets.Resolve(new SimpleAiSettings { AiProvider = "Claude", AiModel = "" });

        Assert.Equal("gemini-3.5-flash-lite", gemini.Model);
        Assert.Equal("deepseek-chat", deepseek.Model);
        Assert.Equal("gpt-6-luna", openai.Model);
        Assert.Equal("claude-haiku-5-5", claude.Model);
    }

    [Fact]
    public void SystemProxyResolver_NormalizesWindowsRegistryProxyStrings()
    {
        Assert.Equal("http://127.0.0.1:10808", SystemProxyResolver.NormalizeProxyUrl("127.0.0.1:10808"));
        Assert.Equal("http://127.0.0.1:7890", SystemProxyResolver.NormalizeProxyUrl("http=127.0.0.1:7890;https=127.0.0.1:7890"));
        Assert.Equal("socks5://127.0.0.1:10808", SystemProxyResolver.NormalizeProxyUrl("socks5://127.0.0.1:10808"));
    }

    [Fact]
    public void RuleEngine_Spring12_CalculatesAffordableStrawberriesInLevel3()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);
        var engine = new AdvisorRuleEngine(repo);

        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "spring",
            DayOfMonth = 12,
            Money = 850,
            DailyLuck = 0.01
        };

        var tips = engine.BuildDailyTips(ctx);
        var sp11 = Assert.Single(tips, t => t.Id == "SP-11");

        Assert.True(sp11.IsSpecialAlert);
        Assert.Contains("最多可买 8 颗", sp11.Level3);
        Assert.True(engine.HasSpecialAlert(tips, Array.Empty<NpcProfile>()));
    }

    [Fact]
    public void RuleEngine_GreenRainDay_PrioritizesGreenRainAlert()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);
        var engine = new AdvisorRuleEngine(repo);

        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 16,
            IsRaining = true,
            IsGreenRainToday = true
        };

        var tips = engine.BuildDailyTips(ctx);
        Assert.Equal("SU-GR-DAY", tips[0].Id);
        Assert.DoesNotContain(tips, t => t.Id == "RAIN-FISH");
    }

    [Fact]
    public void RuleEngine_FallRainWithMissingWalleye_FlagsRainFishAlert()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);
        var engine = new AdvisorRuleEngine(repo);

        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "fall",
            DayOfMonth = 10,
            IsRaining = true,
            MissingBundleItemIds = new HashSet<string> { "140" } // 大眼鱼
        };

        var tips = engine.BuildDailyTips(ctx);
        var rainTip = Assert.Single(tips, t => t.Id == "RAIN-FISH");
        Assert.True(rainTip.IsSpecialAlert);
        Assert.Contains("大眼鱼", rainTip.Level3);
    }

    [Fact]
    public void RuleEngine_WinterAndHighLuck_RecommendsMining()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);
        var engine = new AdvisorRuleEngine(repo);

        var winterCtx = new DayContextSnapshot { Year = 1, Season = "winter", DayOfMonth = 3, DailyLuck = 0.05 };
        var winterAct = engine.BuildActivityRecommendation(winterCtx);
        Assert.Equal("ACT-WINTER", winterAct.Id);
        Assert.Contains("下矿", winterAct.Title);

        var luckyCtx = new DayContextSnapshot { Year = 1, Season = "spring", DayOfMonth = 9, DailyLuck = 0.09 };
        var luckyAct = engine.BuildActivityRecommendation(luckyCtx);
        Assert.Equal("ACT-LUCK-HIGH", luckyAct.Id);
        Assert.Contains("大吉", luckyAct.Title);
    }

    [Fact]
    public async Task MultiModelAiClient_SkipsNetworkWhenDisabledOrMissingKey()
    {
        int callCount = 0;
        using var http = new HttpClient(new StubHandler(_ =>
        {
            callCount++;
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        using var client = new MultiModelAiClient(http);

        var missingKeyConfig = new SimpleAiSettings { AiEnabled = true, AiProvider = "DeepSeek", AiApiKey = "" };
        var res1 = await client.AskAsync(missingKeyConfig, "sys", "usr");
        Assert.False(res1.Success);
        Assert.Contains("API Key", res1.Text);
        Assert.Equal(0, callCount);

        var disabledConfig = new SimpleAiSettings { AiEnabled = false, AiProvider = "DeepSeek", AiApiKey = "sk-test" };
        var res2 = await client.AskAsync(disabledConfig, "sys", "usr");
        Assert.False(res2.Success);
        Assert.Equal(0, callCount);
    }

    [Theory]
    [InlineData("DeepSeek", "{\"choices\":[{\"message\":{\"content\":\"建议先去河边钓鲶鱼。\"}}]}", "建议先去河边钓鲶鱼。")]
    [InlineData("Gemini", "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"明天绿雨记得种树苗。\"}]}}]}", "明天绿雨记得种树苗。")]
    [InlineData("Claude", "{\"content\":[{\"type\":\"text\",\"text\":\"优先把大眼鱼留给献祭。\"}]}", "优先把大眼鱼留给献祭。")]
    public async Task MultiModelAiClient_SupportsOpenAiGeminiAndClaudeProtocols(
        string provider,
        string mockResponseJson,
        string expectedText)
    {
        HttpRequestMessage? capturedRequest = null;
        using var http = new HttpClient(new StubHandler(req =>
        {
            capturedRequest = req;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(mockResponseJson, Encoding.UTF8, "application/json")
            };
        }));
        using var client = new MultiModelAiClient(http);

        var cfg = new SimpleAiSettings
        {
            AiEnabled = true,
            AiProvider = provider,
            AiApiKey = "test-key-123"
        };

        var result = await client.AskAsync(cfg, PromptContextBuilder.SystemPrompt, "今天怎么安排？");

        Assert.True(result.Success, result.Text);
        Assert.Equal(expectedText, result.Text);
        Assert.NotNull(capturedRequest);

        if (provider == "Claude")
            Assert.True(capturedRequest!.Headers.Contains("x-api-key"));
        else if (provider == "Gemini")
            Assert.Contains("generateContent?key=test-key-123", capturedRequest!.RequestUri!.ToString());
        else
            Assert.Equal("Bearer", capturedRequest!.Headers.Authorization?.Scheme);
    }

    [Fact]
    public void PromptContextBuilder_CreatesCompactPromptContainingLiveContext()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "spring",
            DayOfMonth = 12,
            TimeOfDay = 600,
            IsRaining = true,
            Money = 1200,
            CurrentLocationInternalName = "FarmHouse",
            CurrentLocationName = "农舍"
        };
        var quests = new List<QuestAdvice>
        {
            new() { Title = "送鱼", IsPinned = true, TargetItemName = "鲶鱼", RequiredCount = 1, BackpackCount = 0, TargetNpcDisplayName = "威利" }
        };
        var npcs = new List<NpcProfile>
        {
            new()
            {
                DisplayName = "潘妮",
                IsTracked = true,
                FriendshipHearts = 1,
                CurrentLocationInternalName = "Trailer",
                CurrentLocationName = "潘姆与潘妮家",
                NextScheduleWindow = "09:00去鹈鹕镇广场"
            }
        };

        string prompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), quests, npcs);

        Assert.Contains("春季12日", prompt);
        Assert.Contains("去镇广场约40分", prompt);
        Assert.Contains("09:00开门", prompt);
        Assert.Contains("[追踪中]送鱼", prompt);
        Assert.Contains("潘妮", prompt);
        Assert.Contains("09:00去鹈鹕镇广场", prompt);
        Assert.Contains("<2心不可进卧室", prompt);
        Assert.True(prompt.Length < 1100);
    }

    [Fact]
    public void TravelTimeEstimator_EstimatesWalkingAndMountedTimesAccurately()
    {
        Assert.Equal(40, TravelTimeEstimator.EstimateMinutes("FarmHouse", "Town", hasHorse: false));
        Assert.Equal(30, TravelTimeEstimator.EstimateMinutes("FarmHouse", "Town", hasHorse: true));
        Assert.Equal(30, TravelTimeEstimator.EstimateMinutes("Mine", "SeedShop", hasHorse: false));
        Assert.Equal(10, TravelTimeEstimator.EstimateMinutes("FarmHouse", "Farm", hasHorse: false));

        string summary = TravelTimeEstimator.BuildCompactSummary("FarmHouse", hasHorse: false);
        Assert.Contains("步行：", summary);
        Assert.Contains("去镇广场约40分", summary);
        Assert.Contains("去矿井约40分", summary);
    }

    [Fact]
    public void GuideAndPrompts_DifferentiateThreeAdvisorDimensionsAndCleanFormatting()
    {
        var repo = GuideRepository.LoadFromFile(GuideJsonPath);
        // 夏季7日应提前预告 4 天后的夏威夷宴会（夏11）
        var upcoming = repo.GetUpcomingMilestones("summer", 7, 1, lookaheadDays: 7);
        Assert.Contains(upcoming, x => x.Milestone.Id == "SU-11" && x.DaysUntil == 4);

        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 7,
            TimeOfDay = 720,
            DailyLuck = 0.09,
            UpcomingMilestoneNotes = new List<string> { "4天后(11日)：夏威夷宴会" }
        };
        var tips = new AdvisorRuleEngine(repo).BuildDailyTips(ctx);

        string pRoute = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, tips, Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        string pMiss = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.PriorityAndBundle, ctx, tips, Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());
        string pTrade = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.DecisionTradeoff, ctx, tips, Array.Empty<QuestAdvice>(), Array.Empty<NpcProfile>());

        // 三者共享同一个今日主轴
        Assert.Contains("【今日主轴】大吉日：适合下矿冲层", pRoute);
        Assert.Contains("【今日主轴】大吉日：适合下矿冲层", pMiss);
        Assert.Contains("【今日主轴】大吉日：适合下矿冲层", pTrade);

        // 三者各司其职、不混为一谈
        Assert.Contains("【本次聚焦：今日顺路动线】", pRoute);
        Assert.Contains("4天后(11日)：夏威夷宴会", pMiss);
        Assert.Contains("【本次聚焦：近期防错过】", pMiss);
        Assert.Contains("【本次聚焦：资源与任务取舍】", pTrade);

        // 回复格式清洗：去星号、压空行
        string cleaned = MultiModelAiClient.CleanResponseFormatting("1. **先下矿**\n\n2. 准备夏威夷宴会食材\n\n");
        Assert.Equal("1. 先下矿\n2. 准备夏威夷宴会食材", cleaned);
    }

    [Fact]
    public async Task MultiModelAiClient_DetectsThinkingTokenExhaustionAndDisablesThinkingForDeepSeekFlash()
    {
        var ep = AiProviderPresets.Resolve(new SimpleAiSettings { AiProvider = "DeepSeek", AiModel = "deepseek-flash", AiApiKey = "sk-test" });
        using var req = MultiModelAiClient.BuildRequest(ep, "sys", "usr", 450);
        string reqBody = await req.Content!.ReadAsStringAsync();
        Assert.Contains("\"thinking\":{\"type\":\"disabled\"}", reqBody);

        string thinkingExhaustedJson = "{\"choices\":[{\"finish_reason\":\"length\",\"message\":{\"role\":\"assistant\",\"content\":\"\",\"reasoning_content\":\"很长一段内部思考...\"}}]}";
        Assert.True(MultiModelAiClient.IsThinkingTokenExhausted(AiProtocol.OpenAiCompatible, thinkingExhaustedJson));

        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(thinkingExhaustedJson, Encoding.UTF8, "application/json")
        }));
        using var client = new MultiModelAiClient(http);
        var res = await client.AskAsync(new SimpleAiSettings { AiProvider = "DeepSeek", AiApiKey = "sk-test" }, "sys", "usr");
        Assert.False(res.Success);
        Assert.Contains("内部思考", res.Text);
    }

    [Fact]
    public void PromptContextBuilder_IncludesUpToSixGiftableTrackedNpcsAndFiltersAlreadyGifted()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 7,
            TimeOfDay = 600,
            CurrentLocationInternalName = "Farm",
            CurrentLocationName = "农场"
        };

        var npcs = new List<NpcProfile>
        {
            new() { DisplayName = "已送完NPC", IsTracked = true, CanGiftToday = false, CurrentLocationInternalName = "Town", CurrentLocationName = "鹈鹕镇广场" },
            new() { DisplayName = "潘妮", IsTracked = true, CanGiftToday = true, CurrentLocationInternalName = "Trailer", CurrentLocationName = "潘姆与潘妮家", StorageGifts = new() { new() { DisplayName = "伐木秘事", IsLoved = true, SourceLabel = "农舍箱子" } } },
            new() { DisplayName = "莉亚", IsTracked = true, CanGiftToday = true, CurrentLocationInternalName = "Forest", CurrentLocationName = "煤矿森林", BackpackGifts = new() { new() { DisplayName = "沙拉", IsLoved = true, SourceLabel = "背包" } } },
            new() { DisplayName = "阿比盖尔", IsTracked = true, CanGiftToday = true, CurrentLocationInternalName = "SeedShop", CurrentLocationName = "皮埃尔杂货店" },
            new() { DisplayName = "海莉", IsTracked = true, CanGiftToday = true, CurrentLocationInternalName = "Town", CurrentLocationName = "鹈鹕镇广场" },
            new() { DisplayName = "塞巴斯蒂安", IsTracked = true, CanGiftToday = true, IsBirthdayToday = true, CurrentLocationInternalName = "Mountain", CurrentLocationName = "山区" }
        };

        string prompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), npcs);

        Assert.DoesNotContain("已送完NPC", prompt);
        Assert.Contains("共5人", prompt);
        Assert.Contains("塞巴斯蒂安(今日生日)", prompt);
        Assert.Contains("伐木秘事(最爱,农舍箱子)", prompt);
        Assert.Contains("沙拉(最爱,背包)", prompt);
        Assert.Contains("串送同方向", prompt);
    }

    [Fact]
    public void EvaluateGiftCaution_FlagsBundleMuseumBooksQuestsRareAndUniqueValuables()
    {
        // 库存 <= 需求数时拦截；有富余库存（总库存 > 需求数）时不再误伤
        Assert.Equal("献祭缺", AdvisorRuleEngine.EvaluateGiftCaution("140", 1, 105, false, neededForBundle: true, neededForMuseum: false, neededForActiveQuest: false, bundleNeededCount: 1));
        Assert.Equal("", AdvisorRuleEngine.EvaluateGiftCaution("140", 3, 105, false, neededForBundle: true, neededForMuseum: false, neededForActiveQuest: false, bundleNeededCount: 1));
        Assert.Equal("献祭缺", AdvisorRuleEngine.EvaluateGiftCaution("24", 5, 35, false, neededForBundle: true, neededForMuseum: false, neededForActiveQuest: false, bundleNeededCount: 5));

        // 博物馆只需要 1 个：仅剩 1 个时提示「未捐博物馆」，有 2 个及以上可放心当礼物送
        Assert.Equal("未捐博物馆", AdvisorRuleEngine.EvaluateGiftCaution("66", 1, 100, false, neededForBundle: false, neededForMuseum: true, neededForActiveQuest: false));
        Assert.Equal("", AdvisorRuleEngine.EvaluateGiftCaution("66", 5, 100, false, neededForBundle: false, neededForMuseum: true, neededForActiveQuest: false));

        // 技能书、稀有贵重无论几个都保持最高保护
        Assert.Equal("技能书", AdvisorRuleEngine.EvaluateGiftCaution("SkillBook_2", 3, 250, isBook: true, neededForBundle: false, neededForMuseum: false, neededForActiveQuest: false));
        Assert.Equal("稀有贵重", AdvisorRuleEngine.EvaluateGiftCaution("74", 5, 2000, false, neededForBundle: false, neededForMuseum: false, neededForActiveQuest: false));

        Assert.Equal("任务用", AdvisorRuleEngine.EvaluateGiftCaution("143", 1, 200, false, neededForBundle: false, neededForMuseum: false, neededForActiveQuest: true, questNeededCount: 1));
        Assert.Equal("", AdvisorRuleEngine.EvaluateGiftCaution("143", 3, 200, false, neededForBundle: false, neededForMuseum: false, neededForActiveQuest: true, questNeededCount: 1));

        Assert.Equal("贵重独苗", AdvisorRuleEngine.EvaluateGiftCaution("72", totalOwnedAcrossAllContainers: 1, baseSellPrice: 750, false, false, false, false));
        // 同款高价物品库存 >= 2 且无其他冲突时，可放心日常送
        Assert.Equal("", AdvisorRuleEngine.EvaluateGiftCaution("72", totalOwnedAcrossAllContainers: 2, baseSellPrice: 750, false, false, false, false));
        Assert.Equal("", AdvisorRuleEngine.EvaluateGiftCaution("66", totalOwnedAcrossAllContainers: 1, baseSellPrice: 100, false, false, false, false));
    }

    [Fact]
    public void RemoteGiftExtractor_CautionedFallback_PrefersEasyItemsOverSkillBook()
    {
        var storage = new List<GiftMatchItem>
        {
            new() { DisplayName = "怪物图鉴", IsLoved = true, CautionReason = "技能书", SourceLabel = "农舍箱子#2" },
            new() { DisplayName = "紫水晶", IsLoved = true, CautionReason = "未捐博物馆", SourceLabel = "农舍箱子#2" },
            new() { DisplayName = "甜豌豆", IsLoved = false, CautionReason = "献祭缺", SourceLabel = "农舍箱子" }
        };

        var picked = RemoteGiftExtractor.SelectBestExtractableGift(storage, out _);

        Assert.NotNull(picked);
        Assert.Equal("紫水晶", picked!.DisplayName);
    }

    [Fact]
    public void DayOfWeekAndBirthdayCalculation_HandlesCrossSeasonAndYearWrap()
    {
        Assert.Equal("周一", AdvisorRuleEngine.FormatDayOfWeekZh(1));
        Assert.Equal("周六", AdvisorRuleEngine.FormatDayOfWeekZh(6));
        Assert.Equal("周日", AdvisorRuleEngine.FormatDayOfWeekZh(7));
        Assert.Equal("周六", AdvisorRuleEngine.FormatDayOfWeekZh(13));

        Assert.Equal(0, AdvisorRuleEngine.CalculateDaysUntilBirthday("summer", 10, "summer", 10));
        Assert.Equal(4, AdvisorRuleEngine.CalculateDaysUntilBirthday("spring", 26, "summer", 2));
        Assert.Equal(4, AdvisorRuleEngine.CalculateDaysUntilBirthday("winter", 26, "spring", 2));
    }

    [Fact]
    public void PromptContextBuilder_AppliesLongTermGiftCautionWeeklyQuotaAndUpcomingBirthdays()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 6, // 周六，明日周日重置送礼
            TimeOfDay = 630,
            CurrentLocationInternalName = "Farm",
            CurrentLocationName = "农场",
            Money = 1500
        };

        var penny = new NpcProfile
        {
            DisplayName = "潘妮",
            IsTracked = true,
            CanGiftToday = true,
            GiftsThisWeek = 1,
            DaysUntilBirthday = 3,
            FriendshipHearts = 3,
            CurrentLocationInternalName = "Trailer",
            CurrentLocationName = "潘姆与潘妮家",
            StorageGifts = new List<GiftMatchItem>
            {
                new() { DisplayName = "伐木秘事", IsLoved = true, SourceLabel = "农舍箱子", CautionReason = "技能书" },
                new() { DisplayName = "地晶", IsLoved = false, SourceLabel = "农舍箱子#2", CautionReason = "" }
            }
        };

        string routePrompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), new[] { penny });
        Assert.Contains("夏季6日(周六)", routePrompt);
        Assert.Contains("本周1/2", routePrompt);
        Assert.Contains("3天后生日", routePrompt);
        Assert.Contains("地晶(农舍箱子#2)", routePrompt);
        Assert.Contains("[慎送:伐木秘事-技能书]", routePrompt);
        Assert.True(routePrompt.Length < 1100);

        string missPrompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.PriorityAndBundle, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), new[] { penny });
        Assert.Contains("【近期关注生日】潘妮(3天后)", missPrompt);
        Assert.Contains("【明日周日重置送礼】本周未满：潘妮(1/2)", missPrompt);

        // 生日当天即使本周已送满2次，仍标注“生日可加送”且在防错过中提醒今日生日
        var bdayNpc = new NpcProfile
        {
            DisplayName = "海莉",
            IsTracked = true,
            IsBirthdayToday = true,
            DaysUntilBirthday = 0,
            GiftsThisWeek = 2,
            CanGiftToday = true,
            CurrentLocationInternalName = "Town",
            CurrentLocationName = "鹈鹕镇广场"
        };
        string bdayRoute = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), new[] { bdayNpc });
        Assert.Contains("海莉(今日生日)(生日可加送)", bdayRoute);
        Assert.DoesNotContain("本周2/2", bdayRoute);
        string bdayMiss = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.PriorityAndBundle, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), new[] { bdayNpc });
        Assert.Contains("海莉(今日生日)", bdayMiss);

        // 6 人最坏场景（全带日程 + 慎送提醒）Prompt 长度仍保持克制
        var sixNpcs = Enumerable.Range(1, 6).Select(i => new NpcProfile
        {
            DisplayName = $"村民{i}",
            IsTracked = true,
            CanGiftToday = true,
            GiftsThisWeek = 1,
            DaysUntilBirthday = i,
            CurrentLocationInternalName = "Town",
            CurrentLocationName = "鹈鹕镇广场",
            NextScheduleWindow = "12:00去餐吧",
            StorageGifts = new List<GiftMatchItem>
            {
                new() { DisplayName = "地晶", IsLoved = false, SourceLabel = "农舍箱子" },
                new() { DisplayName = "伐木秘事", IsLoved = true, SourceLabel = "农舍箱子", CautionReason = "技能书" }
            }
        }).ToList();
        string sixPrompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), sixNpcs);
        Assert.True(sixPrompt.Length < 1100, $"6人最坏场景Prompt过长：{sixPrompt.Length}字");

        string tradePrompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.DecisionTradeoff, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), new[] { penny });
        Assert.Contains("3心,本周1/2", tradePrompt);
        Assert.Contains("[慎送:伐木秘事-技能书]", tradePrompt);
    }

    [Fact]
    public void LocationAccessEvaluator_BlocksLeahHouseBelowTwoHeartsAndFindsOutdoorMeetWindow()
    {
        // 复现用户实测场景：09:10 莉亚在莉亚小屋，玩家 1 心，12:00 出门去煤矿森林
        var stops = new List<ScheduleStop>
        {
            new(1200, "Forest", "煤矿森林"),
            new(1600, "Saloon", "星之果实餐吧")
        };

        var blocked = LocationAccessEvaluator.EvaluateNpcMeetability(
            "LeahHouse",
            currentTimeOfDay: 910,
            dayOfMonth: 7,
            isRaining: false,
            npcFriendshipHearts: 1,
            stops);

        Assert.False(blocked.CanMeetNow);
        Assert.False(blocked.IsUnreachableToday);
        Assert.Contains("2心", blocked.BlockReason);
        Assert.Contains("12:00去煤矿森林可遇", blocked.EarliestMeetHint);

        // 雨天不出门且未满2心 -> 今日不可见
        var unreachable = LocationAccessEvaluator.EvaluateNpcMeetability(
            "LeahHouse",
            currentTimeOfDay: 910,
            dayOfMonth: 7,
            isRaining: true,
            npcFriendshipHearts: 1,
            Array.Empty<ScheduleStop>());
        Assert.False(unreachable.CanMeetNow);
        Assert.True(unreachable.IsUnreachableToday);
        Assert.Contains("今日不出门", unreachable.EarliestMeetHint);

        // 满2心且过了10:00 -> 可进屋
        var openForFriend = LocationAccessEvaluator.EvaluateNpcMeetability(
            "LeahHouse",
            currentTimeOfDay: 1010,
            dayOfMonth: 7,
            isRaining: false,
            npcFriendshipHearts: 2,
            stops);
        Assert.True(openForFriend.CanMeetNow);

        // 皮埃尔周三休店（社区中心未完成 vs 已完成）
        var wedClosed = LocationAccessEvaluator.EvaluateLocationAccess("SeedShop", 1000, dayOfMonth: 3, false, 0, new WorldUnlockFlags { IsCommunityCenterComplete = false });
        Assert.False(wedClosed.CanEnter);
        Assert.Contains("周三", wedClosed.BlockReason);

        var wedOpen = LocationAccessEvaluator.EvaluateLocationAccess("SeedShop", 1000, dayOfMonth: 3, false, 0, new WorldUnlockFlags { IsCommunityCenterComplete = true });
        Assert.True(wedOpen.CanEnter);

        // 复现阿比盖尔同地图卧室门禁：09:00 杂货店已开，但她 10:30 才离开卧室，未满 2 心进不去！
        var abigailStops = new List<ScheduleStop>
        {
            new(1030, "SeedShop", "皮埃尔杂货店"),
            new(1300, "Town", "鹈鹕镇广场")
        };
        var abigailAt900 = LocationAccessEvaluator.EvaluateNpcMeetability(
            "SeedShop",
            currentTimeOfDay: 900,
            dayOfMonth: 7,
            isRaining: false,
            npcFriendshipHearts: 1,
            abigailStops,
            npcDefaultMap: "SeedShop",
            firstScheduleTimeToday: 1030);
        Assert.False(abigailAt900.CanMeetNow);
        Assert.Contains("卧室", abigailAt900.BlockReason);
        Assert.Contains("10:30出卧室在皮埃尔杂货店可遇", abigailAt900.EarliestMeetHint);

        // 06:00 起床问阿比盖尔时，也不能误报“09:00开门后可见”，必须指向 10:30 出卧室！
        var abigailAt600 = LocationAccessEvaluator.EvaluateNpcMeetability(
            "SeedShop",
            currentTimeOfDay: 600,
            dayOfMonth: 7,
            isRaining: false,
            npcFriendshipHearts: 1,
            abigailStops,
            npcDefaultMap: "SeedShop",
            firstScheduleTimeToday: 1030);
        Assert.False(abigailAt600.CanMeetNow);
        Assert.Contains("10:30出卧室在皮埃尔杂货店可遇", abigailAt600.EarliestMeetHint);

        // 10:30 出卧室后或满 2 心时即可直接送礼
        var abigailAt1030 = LocationAccessEvaluator.EvaluateNpcMeetability(
            "SeedShop",
            currentTimeOfDay: 1030,
            dayOfMonth: 7,
            isRaining: false,
            npcFriendshipHearts: 1,
            abigailStops,
            npcDefaultMap: "SeedShop",
            firstScheduleTimeToday: 1030);
        Assert.True(abigailAt1030.CanMeetNow);

        var abigail2Hearts = LocationAccessEvaluator.EvaluateNpcMeetability(
            "SeedShop",
            currentTimeOfDay: 900,
            dayOfMonth: 7,
            isRaining: false,
            npcFriendshipHearts: 2,
            abigailStops,
            npcDefaultMap: "SeedShop",
            firstScheduleTimeToday: 1030);
        Assert.True(abigail2Hearts.CanMeetNow);

        // 复现用户实测截图场景：09:00 有一条卧室内部移动日程(IsInLockedBedroom=true)，10:30 才出卧室！
        var abigailRealStops = new List<ScheduleStop>
        {
            new(900, "SeedShop", "皮埃尔杂货店", IsInLockedBedroom: true),
            new(1030, "SeedShop", "皮埃尔杂货店", IsInLockedBedroom: false),
            new(1300, "Forest", "煤矿森林", IsInLockedBedroom: false),
            new(2000, "SeedShop", "皮埃尔杂货店", IsInLockedBedroom: true)
        };
        var abigailRealAt600 = LocationAccessEvaluator.EvaluateNpcMeetability(
            "SeedShop", 600, 7, false, 1, abigailRealStops,
            npcDefaultMap: "SeedShop", firstScheduleTimeToday: 900, isCurrentlyInLockedBedroom: true);
        Assert.False(abigailRealAt600.CanMeetNow);
        Assert.Contains("10:30出卧室在皮埃尔杂货店可遇", abigailRealAt600.EarliestMeetHint);

        var abigailRealAt930 = LocationAccessEvaluator.EvaluateNpcMeetability(
            "SeedShop", 930, 7, false, 1, abigailRealStops,
            npcDefaultMap: "SeedShop", firstScheduleTimeToday: 900, isCurrentlyInLockedBedroom: true);
        Assert.False(abigailRealAt930.CanMeetNow);
        Assert.Contains("10:30出卧室在皮埃尔杂货店可遇", abigailRealAt930.EarliestMeetHint);
    }

    [Fact]
    public void IndoorBedroomReachability_DetectsTilesBehindLockedDoorAndIgnoresHallway()
    {
        Assert.Equal(new[] { "Abigail" }, IndoorBedroomReachability.ParseDoorOwnerNpcNames("Door Abigail"));
        Assert.Equal(new[] { "Robin", "Demetrius" }, IndoorBedroomReachability.ParseDoorOwnerNpcNames("Door Robin Demetrius"));
        Assert.True(IndoorBedroomReachability.IsInteriorDoorAction("Door"));
        Assert.True(IndoorBedroomReachability.IsInteriorDoorAction("Door Abigail"));
        Assert.False(IndoorBedroomReachability.IsInteriorDoorAction("Message \"Hello\""));
        Assert.Empty(IndoorBedroomReachability.ParseDoorOwnerNpcNames("Door"));
        Assert.Empty(IndoorBedroomReachability.ParseDoorOwnerNpcNames("Message \"Hello\""));

        // 构造 7x5 简化杂货店：x=0..2 大厅(入口在 1,4)，x=3 为墙(仅 3,2 是卧室门)，x=4..6 为阿比盖尔卧室
        var walkable = new bool[7, 5];
        for (int x = 0; x < 7; x++)
        {
            for (int y = 0; y < 5; y++)
            {
                if (x == 3 && y != 2)
                    continue;
                walkable[x, y] = true;
            }
        }

        var entries = new[] { (1, 4) };
        var lockedReach = new IndoorBedroomReachability.PrecomputedMapReachability(
            walkable,
            new[] { new BedroomDoorSpec(3, 2, new[] { "Abigail" }, "阿比盖尔卧室", IsLocked: true) },
            entries);
        Assert.Null(lockedReach.GetBedroomInfo(1, 2)); // 大厅可达
        var lockedBedroom = lockedReach.GetBedroomInfo(5, 2);
        Assert.NotNull(lockedBedroom);
        Assert.True(lockedBedroom!.IsLocked);          // 卧室被锁门隔离

        // 满2心解锁后，卧室变为可进
        var unlockedReach = new IndoorBedroomReachability.PrecomputedMapReachability(
            walkable,
            new[] { new BedroomDoorSpec(3, 2, new[] { "Abigail" }, "阿比盖尔卧室", IsLocked: false) },
            entries);
        var unlockedBedroom = unlockedReach.GetBedroomInfo(5, 2);
        Assert.NotNull(unlockedBedroom);
        Assert.False(unlockedBedroom!.IsLocked);
    }

    [Fact]
    public void IndoorBedroomReachability_DistinguishesMultipleBedroomsByOwnerAndLockState()
    {
        // 模拟皮埃尔杂货店 11x6：
        // y=4..5 为大厅（入口在 5,5）；y=3 为墙，其中 (2,3) 是阿比盖尔卧室门，(8,3) 是皮埃尔/卡洛琳卧室门
        // x=0..4, y=0..2 为阿比盖尔卧室；x=5 为隔墙；x=6..10, y=0..2 为皮埃尔/卡洛琳卧室；(9,1) 为不可走床铺家具
        var walkable = new bool[11, 6];
        for (int x = 0; x < 11; x++)
        {
            for (int y = 0; y < 6; y++)
            {
                if (y == 3 && x != 2 && x != 8)
                    continue;
                if (y <= 2 && x == 5)
                    continue;
                walkable[x, y] = true;
            }
        }
        walkable[9, 1] = false; // 皮埃尔卧室内的家具/床

        var doors = new List<BedroomDoorSpec>
        {
            new(2, 3, new[] { "Abigail" }, "阿比盖尔卧室", IsLocked: false),
            new(8, 3, new[] { "Pierre", "Caroline" }, "皮埃尔/卡洛琳卧室", IsLocked: true)
        };
        var reach = new IndoorBedroomReachability.PrecomputedMapReachability(walkable, doors, new[] { (5, 5) });

        // 大厅返回 null
        Assert.Null(reach.GetBedroomInfo(5, 4));

        // 阿比盖尔自己的卧室：识别出归属且未上锁
        var abiRoom = reach.GetBedroomInfo(1, 1);
        Assert.NotNull(abiRoom);
        Assert.Equal("阿比盖尔卧室", abiRoom!.OwnerDisplayLabel);
        Assert.False(abiRoom.IsLocked);

        // 皮埃尔/卡洛琳卧室（含床铺家具格）：识别出归属且已上锁
        var pierreRoom = reach.GetBedroomInfo(8, 1);
        Assert.NotNull(pierreRoom);
        Assert.Equal("皮埃尔/卡洛琳卧室", pierreRoom!.OwnerDisplayLabel);
        Assert.True(pierreRoom.IsLocked);

        var pierreBed = reach.GetBedroomInfo(9, 1);
        Assert.NotNull(pierreBed);
        Assert.Equal("皮埃尔/卡洛琳卧室", pierreBed!.OwnerDisplayLabel);
        Assert.True(pierreBed.IsLocked);
    }

    [Fact]
    public void LocationAccessEvaluator_ReportsSpecificOwnerWhenHighHeartNpcEntersLockedOtherBedroom()
    {
        // 阿比盖尔已 4 心（自己卧室可进），但此刻走进未满 2 心的皮埃尔/卡洛琳卧室
        var stops = new List<ScheduleStop>
        {
            new(1100, "SeedShop", "皮埃尔杂货店", IsInLockedBedroom: false)
        };

        var result = LocationAccessEvaluator.EvaluateNpcMeetability(
            currentLocationInternalName: "SeedShop",
            currentTimeOfDay: 930,
            dayOfMonth: 5,
            isRaining: false,
            npcFriendshipHearts: 4,
            upcomingStops: stops,
            npcDefaultMap: "SeedShop",
            isCurrentlyInLockedBedroom: true,
            lockedBedroomLabel: "皮埃尔/卡洛琳卧室");

        Assert.False(result.CanMeetNow);
        Assert.Equal("未满2心进不了皮埃尔/卡洛琳卧室", result.BlockReason);
        Assert.Equal("11:00出卧室在皮埃尔杂货店可遇", result.EarliestMeetHint);
    }

    [Fact]
    public void FormatNpcSocialStatus_ShowsDailyTalkWeeklyGiftQuotaAndUpcomingBirthday()
    {
        var untalked = new NpcProfile { TalkedToToday = false, GiftsThisWeek = 0, CanGiftToday = true, DaysUntilBirthday = 3 };
        Assert.Equal("今日未聊 | 本周送礼 0/2(今日可送) | 距生日3天", AdvisorRuleEngine.FormatNpcSocialStatus(untalked));

        var giftedToday = new NpcProfile { TalkedToToday = true, GiftedToday = true, GiftsThisWeek = 1, CanGiftToday = false };
        Assert.Equal("今日已聊 | 本周送礼 1/2(今日已送)", AdvisorRuleEngine.FormatNpcSocialStatus(giftedToday));

        var weeklyFull = new NpcProfile { TalkedToToday = true, GiftedToday = false, GiftsThisWeek = 2, CanGiftToday = false };
        Assert.Equal("今日已聊 | 本周送礼 2/2(已满)", AdvisorRuleEngine.FormatNpcSocialStatus(weeklyFull));

        var birthday = new NpcProfile { TalkedToToday = false, IsBirthdayToday = true, GiftedToday = false, GiftsThisWeek = 2, CanGiftToday = true };
        Assert.Equal("今日未聊 | 今日生日(可加送礼物)", AdvisorRuleEngine.FormatNpcSocialStatus(birthday));
    }

    [Fact]
    public void FormatCompactSchedule_DeduplicatesConsecutiveSameLocationsButKeepsBedroomTransitions()
    {
        // 连续同地点（如广场->广场、镇长庄园->镇长庄园）自动合并
        string lewis = AdvisorRuleEngine.FormatCompactSchedule(new[]
        {
            (800, "镇长庄园"),
            (1000, "鹈鹕镇广场"),
            (1040, "鹈鹕镇广场"),
            (1600, "镇长庄园"),
            (2000, "镇长庄园")
        });
        Assert.Equal("08:00 镇长庄园 -> 10:00 鹈鹕镇广场 -> 16:00 镇长庄园", lewis);

        // 卧室 -> 大厅 标签不同，完整保留以体现出卧室节点
        string abigail = AdvisorRuleEngine.FormatCompactSchedule(new[]
        {
            (900, "皮埃尔杂货店(卧室)"),
            (1030, "皮埃尔杂货店"),
            (1300, "煤矿森林")
        });
        Assert.Equal("09:00 皮埃尔杂货店(卧室) -> 10:30 皮埃尔杂货店 -> 13:00 煤矿森林", abigail);
    }

    [Fact]
    public void RemoteGiftExtractor_PicksHighestQualitySafeGiftAndBlocksCautionedItems()
    {
        // 1. 有慎送最爱 + 安全最爱（多星级）+ 安全喜欢 -> 严禁取慎送，优先取最高星级安全最爱
        var storage = new List<GiftMatchItem>
        {
            new() { DisplayName = "伐木秘事", IsLoved = true, Quality = 0, CautionReason = "技能书", SourceLabel = "农舍箱子" },
            new() { DisplayName = "向日葵", IsLoved = true, Quality = 0, CautionReason = "", SourceLabel = "农舍箱子" },
            new() { DisplayName = "向日葵", IsLoved = true, Quality = 2, CautionReason = "", SourceLabel = "农舍箱子#2" },
            new() { DisplayName = "黄水仙", IsLoved = false, Quality = 4, CautionReason = "", SourceLabel = "农舍箱子" }
        };
        var picked = RemoteGiftExtractor.SelectBestExtractableGift(storage, out var blocked);
        Assert.NotNull(picked);
        Assert.Equal("向日葵", picked!.DisplayName);
        Assert.Equal(2, picked.Quality);
        Assert.Equal("[金]", RemoteGiftExtractor.FormatQualitySuffix(picked.Quality));
        Assert.NotNull(blocked);
        Assert.Equal("伐木秘事", blocked!.DisplayName);

        // 2. 仓库全都是慎送品 -> 兜底返回最佳慎送品（标注慎送原因供玩家自行决定）
        var onlyCautioned = new List<GiftMatchItem>
        {
            new() { DisplayName = "紫水晶", IsLoved = true, Quality = 0, CautionReason = "未捐博物馆", SourceLabel = "农舍箱子#2" },
            new() { DisplayName = "地晶", IsLoved = false, Quality = 0, CautionReason = "献祭缺", SourceLabel = "农舍箱子#2" }
        };
        var fallback = RemoteGiftExtractor.SelectBestExtractableGift(onlyCautioned, out var cautionedTop);
        Assert.NotNull(fallback);
        Assert.True(fallback!.IsCautioned);
        Assert.Equal("紫水晶", fallback.DisplayName);
        Assert.Equal("未捐博物馆", fallback.CautionReason);
        Assert.Equal("紫水晶", cautionedTop!.DisplayName);

        // 3. 慎送品不再被前置硬拦截（仅拦截空引用）；联机客机跨图必须被拦截
        onlyCautioned[0].SourceChestRef = new object();
        onlyCautioned[0].SourceItemRef = new object();
        Assert.True(RemoteGiftExtractor.ValidateExtractPreconditions(onlyCautioned[0], out _));
        Assert.False(RemoteGiftExtractor.ValidateExtractPreconditions(picked, out string err2));
        Assert.Contains("引用已失效", err2);

        Assert.True(RemoteGiftExtractor.CanExtractInMultiplayerMode(isMultiplayer: false, isMasterGame: true, isSameLocation: false, out _));
        Assert.True(RemoteGiftExtractor.CanExtractInMultiplayerMode(isMultiplayer: true, isMasterGame: true, isSameLocation: false, out _));
        Assert.True(RemoteGiftExtractor.CanExtractInMultiplayerMode(isMultiplayer: true, isMasterGame: false, isSameLocation: true, out _));
        Assert.False(RemoteGiftExtractor.CanExtractInMultiplayerMode(isMultiplayer: true, isMasterGame: false, isSameLocation: false, out string mpErr));
        Assert.Contains("联机客机", mpErr);
    }

    [Fact]
    public void TravelTimeEstimator_HandlesSveCustomLocationsWithoutTreatingThemAsTown()
    {
        // SVE 蓝月葡萄园应归类到煤矿森林方向，而非镇广场
        Assert.Equal(TravelTimeEstimator.Hub.Forest, TravelTimeEstimator.MapToHub("Custom_BlueMoonVineyard"));
        Assert.Equal(30, TravelTimeEstimator.EstimateMinutes("Town", "Custom_BlueMoonVineyard", hasHorse: false));

        // SVE 未知远郊图（如猩红荒地/高地）归 CustomRemote，绝不误判为镇广场 10 分钟
        Assert.Equal(TravelTimeEstimator.Hub.CustomRemote, TravelTimeEstimator.MapToHub("Custom_CrimsonBadlands"));
        Assert.Equal(50, TravelTimeEstimator.EstimateMinutes("Town", "Custom_CrimsonBadlands", hasHorse: false));
        Assert.Equal(10, TravelTimeEstimator.EstimateMinutes("Custom_CrimsonBadlands", "Custom_CrimsonBadlands", hasHorse: false));
    }

    [Fact]
    public void AdvisorSessionCache_PersistsWithinSameDayAndClearsOnNextDay()
    {
        var cache = new AdvisorSessionCache();
        var day7 = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 7 };
        var day8 = new DayContextSnapshot { Year = 1, Season = "summer", DayOfMonth = 8 };

        cache.EnsureDay(day7);
        Assert.True(cache.TryBeginLoading(AiPromptPreset.TodayRoute));
        Assert.False(cache.TryBeginLoading(AiPromptPreset.PriorityAndBundle)); // 加载中防重入
        cache.CompleteLoading(AiPromptPreset.TodayRoute, true, "09:10 先去镇广场", 910, "煤矿森林");

        Assert.True(cache.TryGet(AiPromptPreset.TodayRoute, out var cached));
        Assert.Equal("09:10 先去镇广场", cached!.Text);
        Assert.Equal(910, cached.GeneratedTimeOfDay);
        Assert.Equal(AiPromptPreset.TodayRoute, cache.GetLastViewed()!.Preset);

        // 同日重新打开手机依然常驻
        cache.EnsureDay(day7);
        Assert.NotNull(cache.GetLastViewed());

        // 跨天自动失效清空
        cache.EnsureDay(day8);
        Assert.Null(cache.GetLastViewed());
        Assert.False(cache.TryGet(AiPromptPreset.TodayRoute, out _));
    }

    [Fact]
    public void PromptContextBuilder_MarksBlockedIndoorNpcAndEnforcesTimedSteps()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 7,
            TimeOfDay = 910,
            CurrentLocationInternalName = "Forest",
            CurrentLocationName = "煤矿森林"
        };

        var leah = new NpcProfile
        {
            DisplayName = "莉亚",
            IsTracked = true,
            CanGiftToday = true,
            CanMeetNow = false,
            AccessBlockReason = "需≥2心且10:00开门",
            EarliestMeetHint = "12:00去煤矿森林可遇",
            CurrentLocationInternalName = "LeahHouse",
            CurrentLocationName = "莉亚小屋",
            BackpackGifts = new List<GiftMatchItem> { new() { DisplayName = "黄水仙", IsLoved = false, SourceLabel = "背包" } }
        };

        string prompt = PromptContextBuilder.BuildUserPrompt(AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), new[] { leah });
        Assert.Contains("[当前不可见(需≥2心且10:00开门)，最早12:00去煤矿森林可遇，此前切勿安排]", prompt);
        Assert.DoesNotContain("现于莉亚小屋", prompt);
        Assert.Contains("每步必须以具体游戏参考时间开头", prompt);
        Assert.Contains("严禁在出门准备步骤提前列要带哪些礼物", prompt);
        Assert.Contains("严禁安排去标有[当前不可见]或[今日全程不可见]的 NPC", prompt);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_responder(request));
    }
}
