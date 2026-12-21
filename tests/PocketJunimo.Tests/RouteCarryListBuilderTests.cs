using PocketJunimo.AI;
using PocketJunimo.Core;
using Xunit;

namespace PocketJunimo.Tests;

public class RouteCarryListBuilderTests
{
    private static List<NpcProfile> CreateSampleTrackedNpcs() => new()
    {
        new NpcProfile
        {
            InternalName = "Abigail",
            DisplayName = "阿比盖尔",
            IsTracked = true,
            CanGiftToday = true,
            StorageGifts = new()
            {
                new GiftMatchItem { DisplayName = "紫水晶", IsLoved = true, SourceLabel = "农舍箱子#2", CautionReason = "未捐博物馆" },
                new GiftMatchItem { DisplayName = "黄水晶", IsLoved = false, SourceLabel = "农舍箱子#2" }
            }
        },
        new NpcProfile
        {
            InternalName = "Penny",
            DisplayName = "潘妮",
            IsTracked = true,
            CanGiftToday = true,
            StorageGifts = new()
            {
                new GiftMatchItem { DisplayName = "黄水晶", IsLoved = false, SourceLabel = "农舍箱子#2" }
            }
        },
        new NpcProfile
        {
            InternalName = "Leah",
            DisplayName = "莉亚",
            IsTracked = true,
            CanGiftToday = true,
            StorageGifts = new()
            {
                new GiftMatchItem { DisplayName = "黄水仙", IsLoved = false, SourceLabel = "农舍箱子#1" }
            }
        }
    };

    [Fact]
    public void ExactRepro_StripsUnscheduledOrphanGiftAndPrependsAccurateCarryList()
    {
        var npcs = CreateSampleTrackedNpcs();
        string raw =
            "07:50 照料完田地，带黄水晶×1、黄水仙×1、镐和食物，空出背包直奔矿井。\n" +
            "08:30 到矿井冲层，大吉日优先下到20层以上，途中留意铜矿和晶球。\n" +
            "13:00 出矿去煤矿森林，遇阿比盖尔送黄水晶（本周1/2），顺逛猪车。\n" +
            "14:30 若体力尚可回矿补层，否则收工；潘妮、莉亚今日不顺路，跳过。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.StartsWith("出门携带：黄水晶x1(农舍箱子#2)\n", result);
        Assert.DoesNotContain("黄水仙", result);
        Assert.Contains("遇阿比盖尔送黄水晶", result);
    }

    [Fact]
    public void CleanRoute_SynthesizesCarryHeaderAtTop()
    {
        var npcs = CreateSampleTrackedNpcs();
        string raw =
            "07:50 照料完田地，带镐和食物直奔矿井。\n" +
            "13:00 出矿去煤矿森林，遇阿比盖尔送黄水晶，顺逛猪车。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.StartsWith("出门携带：黄水晶x1(农舍箱子#2)\n", result);
        Assert.Contains("07:50 照料完田地，带镐和食物直奔矿井。", result);
    }

    [Fact]
    public void MultipleNpcsSameGift_AggregatesQuantity()
    {
        var npcs = CreateSampleTrackedNpcs();
        string raw =
            "08:00 到鹈鹕镇广场遇潘妮送黄水晶。\n" +
            "13:00 去煤矿森林遇阿比盖尔送黄水晶。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.StartsWith("出门携带：黄水晶x2(农舍箱子#2)\n", result);
    }

    [Fact]
    public void NegatedParentheticalCaution_DoesNotTriggerWrongGift()
    {
        var npcs = CreateSampleTrackedNpcs();
        string raw = "13:00 去煤矿森林遇阿比盖尔送黄水晶（别送紫水晶）。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.StartsWith("出门携带：黄水晶x1(农舍箱子#2)\n", result);
        Assert.DoesNotContain("紫水晶x1", result);
    }

    [Fact]
    public void NoNpcScheduled_OmitsCarryHeaderAndStripsOrphanPackingGifts()
    {
        var npcs = CreateSampleTrackedNpcs();
        string raw =
            "07:50 照料完田地，带黄水晶×1、黄水仙×1和镐去矿井。\n" +
            "08:30 全天矿井冲层；阿比盖尔、潘妮、莉亚今日不顺路，跳过。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.DoesNotContain("出门携带：", result);
        Assert.DoesNotContain("黄水晶", result);
        Assert.DoesNotContain("黄水仙", result);
    }

    [Fact]
    public void BackpackGift_LabelsAsAlreadyInBackpack()
    {
        var npcs = new List<NpcProfile>
        {
            new()
            {
                InternalName = "Abigail",
                DisplayName = "阿比盖尔",
                IsTracked = true,
                CanGiftToday = true,
                BackpackGifts = new()
                {
                    new GiftMatchItem { DisplayName = "黄水晶", IsLoved = false, SourceLabel = "背包" }
                }
            }
        };

        string result = RouteCarryListBuilder.Apply("13:00 煤矿森林遇阿比盖尔送黄水晶。", npcs);

        Assert.StartsWith("出门携带：黄水晶x1(背包已有)\n", result);
    }

    [Fact]
    public void OverAllocatedGift_CapsAtActualStockAndWarns()
    {
        var npcs = new List<NpcProfile>
        {
            new()
            {
                InternalName = "Abigail",
                DisplayName = "阿比盖尔",
                IsTracked = true,
                CanGiftToday = true,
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
                CanGiftToday = true,
                StorageGifts = new()
                {
                    new GiftMatchItem { DisplayName = "黄水晶", Count = 1, SourceLabel = "农舍箱子#2" }
                }
            }
        };

        string raw =
            "08:00 到鹈鹕镇广场遇潘妮送黄水晶。\n" +
            "13:00 去煤矿森林遇阿比盖尔送黄水晶。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.StartsWith("出门携带：黄水晶x1(农舍箱子#2，仅存1个只够送1人)\n", result);
        Assert.DoesNotContain("黄水晶x2", result);
    }

    [Fact]
    public void PromptContextBuilder_EmitsStockCountAndSharedShortageWarning()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 7,
            TimeOfDay = 710,
            CurrentLocationInternalName = "Farm",
            CurrentLocationName = "农场"
        };
        var npcs = new List<NpcProfile>
        {
            new()
            {
                InternalName = "Abigail",
                DisplayName = "阿比盖尔",
                IsTracked = true,
                CanGiftToday = true,
                CanMeetNow = true,
                CurrentLocationInternalName = "Forest",
                CurrentLocationName = "煤矿森林",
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

        string prompt = PromptContextBuilder.BuildUserPrompt(
            AiPromptPreset.TodayRoute, ctx, Array.Empty<ProgressiveTip>(), Array.Empty<QuestAdvice>(), npcs);

        Assert.Contains("黄水晶(存1,农舍箱子#2)", prompt);
        Assert.Contains("【库存共享限制】黄水晶全图仅存1个(阿比盖尔/潘妮共用，最多送1人)", prompt);
    }

    [Fact]
    public void NegatedCommaSubClause_DoesNotAddSweetPeaToCarryList()
    {
        var npcs = new List<NpcProfile>
        {
            new()
            {
                InternalName = "Leah",
                DisplayName = "莉亚",
                IsTracked = true,
                CanGiftToday = true,
                StorageGifts = new()
                {
                    new GiftMatchItem { DisplayName = "黄水仙", Count = 1, SourceLabel = "农舍箱子" },
                    new GiftMatchItem { DisplayName = "辣椒", Count = 1, SourceLabel = "农舍箱子", CautionReason = "献祭缺" }
                }
            },
            new()
            {
                InternalName = "Marnie",
                DisplayName = "玛妮",
                IsTracked = true,
                CanGiftToday = true,
                StorageGifts = new()
                {
                    new GiftMatchItem { DisplayName = "甜豌豆", Count = 1, SourceLabel = "农舍箱子", CautionReason = "献祭缺" }
                }
            }
        };

        string raw =
            "06:00 先收夏季作物、浇水，体力留足再出门。\n" +
            "12:00 海滩遇莉亚，送黄水仙（本周1/2），辣椒留着献祭别送。\n" +
            "16:00 回程顺路去玛妮牧场，找玛妮聊两句刷好感，甜豌豆别当礼送。";

        string result = RouteCarryListBuilder.Apply(raw, npcs);

        Assert.StartsWith("出门携带：黄水仙x1(农舍箱子)\n", result);
        Assert.DoesNotContain("甜豌豆x1", result);
        Assert.DoesNotContain("辣椒x1", result);
    }
}
