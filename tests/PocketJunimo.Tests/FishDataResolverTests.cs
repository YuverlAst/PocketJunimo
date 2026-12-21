using PocketJunimo.Core;
using Xunit;

namespace PocketJunimo.Tests;

public class FishDataResolverTests
{
    [Fact]
    public void ParseAndFormat_Flounder_GivesLocationSeasonTimeWeather()
    {
        // 原版 1.6 Data/Fish 中 267 (Flounder/比目鱼) 的真实数据格式
        var parsed = FishDataResolver.ParseFishDataLine("Flounder/50/sinker/4/16/600 2000/spring summer/both/684 .1/2/.3/.2/0");
        Assert.NotNull(parsed);
        Assert.False(parsed!.IsTrap);
        Assert.Equal("06:00-20:00", parsed.TimeWindowsZh);
        Assert.Equal("春/夏", parsed.SeasonsZh);
        Assert.Equal("不限", parsed.WeatherZh);

        bool ok = FishDataResolver.FormatFishHints("比目鱼", parsed, new[] { "海滩", "姜岛南部", "姜岛西部" }, out string l1, out string l2);
        Assert.True(ok);
        Assert.Equal("前往海滩、姜岛垂钓（春/夏）。", l1);
        Assert.Equal("比目鱼：地点：海滩、姜岛；季节：春/夏；时段：06:00-20:00；天气：不限。", l2);
    }

    [Fact]
    public void ParseAndFormat_CrabPotFish_GivesTrapInstructions()
    {
        var parsed = FishDataResolver.ParseFishDataLine("Lobster/trap/.05/688 .45/ocean/2/20");
        Assert.NotNull(parsed);
        Assert.True(parsed!.IsTrap);

        bool ok = FishDataResolver.FormatFishHints("龙虾", parsed, Array.Empty<string>(), out string l1, out string l2);
        Assert.True(ok);
        Assert.Contains("蟹笼", l1);
        Assert.Contains("海滩水域", l2);
    }

    [Fact]
    public void ParseAndFormat_RainyMultiWindowFish_FormatsCorrectly()
    {
        var parsed = FishDataResolver.ParseFishDataLine("Eel/70/smooth/12/80/1600 2600/spring fall/rainy/689 .35/1/.55/.1/0");
        Assert.NotNull(parsed);
        Assert.Equal("16:00-02:00", parsed!.TimeWindowsZh);
        Assert.Equal("春/秋", parsed.SeasonsZh);
        Assert.Equal("雨天", parsed.WeatherZh);

        bool ok = FishDataResolver.FormatFishHints("鳗鱼", parsed, new[] { "海滩" }, out _, out string l2);
        Assert.True(ok);
        Assert.Equal("鳗鱼：地点：海滩；季节：春/秋；时段：16:00-02:00；天气：雨天。", l2);
    }

    [Fact]
    public void PromptContextBuilder_IncludesAcquireLocationForMissingQuestItem()
    {
        var ctx = new DayContextSnapshot
        {
            Year = 1,
            Season = "summer",
            DayOfMonth = 9,
            TimeOfDay = 650,
            CurrentLocationInternalName = "Farm",
            CurrentLocationName = "农场"
        };
        var quests = new List<QuestAdvice>
        {
            new()
            {
                Title = "送货：谢恩",
                IsPinned = true,
                TargetItemName = "比目鱼",
                RequiredCount = 1,
                BackpackCount = 0,
                TargetNpcDisplayName = "谢恩",
                HintLevel1 = "前往海滩、姜岛垂钓（春/夏）。"
            }
        };

        string prompt = PocketJunimo.AI.PromptContextBuilder.BuildUserPrompt(
            PocketJunimo.AI.AiPromptPreset.TodayRoute,
            ctx,
            Array.Empty<ProgressiveTip>(),
            quests,
            Array.Empty<NpcProfile>());

        Assert.Contains("获取:前往海滩、姜岛垂钓（春/夏）", prompt);
    }
}
