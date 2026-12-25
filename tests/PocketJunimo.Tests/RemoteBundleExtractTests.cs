using PocketJunimo.Core;
using Xunit;

namespace PocketJunimo.Tests;

public class RemoteBundleExtractTests
{
    [Fact]
    public void ParseUncompletedBundleSlots_SkipsAlreadyCompletedBundle()
    {
        // 4 个候选槽位但只需交 2 个（fields[4] = 2），已有 2 个为 true -> 整包已完成
        string bundleValue = "Artisan/BO 12 1/424 1 0 426 1 0 428 1 0 440 1 0/1/2//工匠收集包";
        bool[] slots = { true, false, true, false };

        var reqs = BundleExtractPlanner.ParseUncompletedBundleSlots("Pantry/5", bundleValue, slots);

        Assert.Empty(reqs);
    }

    [Fact]
    public void ParseUncompletedBundleSlots_ExtractsLocalizedNameCountAndQuality()
    {
        string bundleValue = "Quality Crops/BO 15 1/24 5 2 254 5 2 272 5 2 270 5 2/6/3//高品质作物收集包";
        bool[] slots = { false, true, false, false };

        var reqs = BundleExtractPlanner.ParseUncompletedBundleSlots("Pantry/1", bundleValue, slots);

        Assert.Equal(3, reqs.Count);
        Assert.Equal("茶水间", reqs[0].AreaNameZh);
        Assert.Equal("高品质作物收集包", reqs[0].BundleName);
        Assert.Equal("24", reqs[0].BareItemId);
        Assert.Equal(5, reqs[0].RequiredCount);
        Assert.Equal(2, reqs[0].MinQuality);
    }

    [Fact]
    public void ParseUncompletedBundleSlots_SkipsVaultGoldBundles()
    {
        string bundleValue = "2,500g/O 220 3/-1 2500 2500/4///2,500金收集包";
        bool[] slots = { false };

        var reqs = BundleExtractPlanner.ParseUncompletedBundleSlots("Vault/23", bundleValue, slots);

        Assert.Empty(reqs);
    }

    [Fact]
    public void SelectStacksForRequirement_PrefersLowestQualifyingQuality()
    {
        var chestStacks = new[]
        {
            new BundleExtractPlanner.CandidateStack(0, Stack: 3, Quality: 4, SourceLabel: "农舍箱子#1"),
            new BundleExtractPlanner.CandidateStack(1, Stack: 2, Quality: 0, SourceLabel: "农舍箱子#2"),
            new BundleExtractPlanner.CandidateStack(2, Stack: 4, Quality: 2, SourceLabel: "农舍箱子#3")
        };

        // 普通献祭：优先拿普通星（Quality=0），不浪费铱星
        var normalPick = BundleExtractPlanner.SelectStacksForRequirement(1, 0, minQuality: 0, chestStacks);
        Assert.Single(normalPick);
        Assert.Equal(0, normalPick[0].Quality);
        Assert.Equal("农舍箱子#2", normalPick[0].SourceLabel);

        // 金星献祭（需5个）：跳过普通星，先拿4个金星再补1个铱星
        var goldPick = BundleExtractPlanner.SelectStacksForRequirement(5, 0, minQuality: 2, chestStacks);
        Assert.Equal(2, goldPick.Count);
        Assert.Equal(2, goldPick[0].Quality);
        Assert.Equal(4, goldPick[1].Quality);
    }

    [Fact]
    public void SelectStacksForRequirement_SkipsWhenBackpackAlreadyEnoughOrTotalInsufficient()
    {
        var chestStacks = new[]
        {
            new BundleExtractPlanner.CandidateStack(0, Stack: 2, Quality: 2, SourceLabel: "农舍箱子")
        };

        // 背包已有 5 个，无需提取
        Assert.Empty(BundleExtractPlanner.SelectStacksForRequirement(5, inBackpackQualifyingCount: 5, minQuality: 2, chestStacks));

        // 背包 1 + 仓库 2 = 3 < 5，不够交齐，不半途提取
        Assert.Empty(BundleExtractPlanner.SelectStacksForRequirement(5, inBackpackQualifyingCount: 1, minQuality: 2, chestStacks));

        // 背包 3 + 仓库 2 = 5，刚好凑齐，只提取仓库的 2 个
        var exactPick = BundleExtractPlanner.SelectStacksForRequirement(5, inBackpackQualifyingCount: 3, minQuality: 2, chestStacks);
        Assert.Single(exactPick);
    }

    [Fact]
    public void FormatBatchExtractResult_ProducesClearSummary()
    {
        Assert.Equal("已提取 3 项献祭材料到背包", RemoteGiftExtractor.FormatBatchExtractResult(3, 0, 0, 0));
        Assert.Equal("已提取 2 项(背包已满)", RemoteGiftExtractor.FormatBatchExtractResult(2, 1, 0, 0));
        Assert.Equal("背包已满，无法提取献祭材料", RemoteGiftExtractor.FormatBatchExtractResult(0, 1, 0, 0));
        Assert.Equal("已提取 4 项博物馆藏品到背包", RemoteGiftExtractor.FormatBatchExtractResult(4, 0, 0, 0, "博物馆藏品"));
        Assert.Equal("背包已满，无法提取博物馆藏品", RemoteGiftExtractor.FormatBatchExtractResult(0, 1, 0, 0, "博物馆藏品"));
    }

    [Fact]
    public void GroupByBundle_GroupsItemsByRoomAndBundleName()
    {
        var items = new List<BundleExtractItem>
        {
            new() { AreaName = "茶水间", BundleName = "夏季作物", DisplayName = "番茄" },
            new() { AreaName = "工艺室", BundleName = "夏季觅食", DisplayName = "葡萄" },
            new() { AreaName = "茶水间", BundleName = "夏季作物", DisplayName = "蓝莓" },
            new() { AreaName = "工艺室", BundleName = "夏季觅食", DisplayName = "甜豌豆" }
        };

        var groups = BundleExtractPlanner.GroupByBundle(items);

        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, g => g.AreaName == "茶水间" && g.BundleName == "夏季作物" && g.Items.Count == 2);
        Assert.Contains(groups, g => g.AreaName == "工艺室" && g.BundleName == "夏季觅食" && g.Items.Count == 2);
    }

    [Fact]
    public void ComputeActuallyAddedCount_HandlesFullPartialAndBlockedInventoryWithoutDuping()
    {
        // 全部放入（remaining = 0）
        Assert.Equal(5, RemoteGiftExtractor.ComputeActuallyAddedCount(requestedTake: 5, remainingStackAfterAdd: 0));
        // 背包无空位但已有 997 堆叠：只塞进 2 个、退回 3 个 -> 只扣原箱 2 个，绝不刷物
        Assert.Equal(2, RemoteGiftExtractor.ComputeActuallyAddedCount(requestedTake: 5, remainingStackAfterAdd: 3));
        // 背包完全满：退回 5 个 -> 扣 0 个
        Assert.Equal(0, RemoteGiftExtractor.ComputeActuallyAddedCount(requestedTake: 5, remainingStackAfterAdd: 5));
        // 异常边界保护
        Assert.Equal(0, RemoteGiftExtractor.ComputeActuallyAddedCount(requestedTake: 0, remainingStackAfterAdd: 0));
        Assert.Equal(0, RemoteGiftExtractor.ComputeActuallyAddedCount(requestedTake: 5, remainingStackAfterAdd: 9));
    }
}
