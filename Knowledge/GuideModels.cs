using System.Text.Json.Serialization;

namespace PelicanPocket.Knowledge;

public sealed class GuideDatabase
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.6";

    [JsonPropertyName("locale")]
    public string Locale { get; set; } = "zh-CN";

    [JsonPropertyName("seasonalMilestones")]
    public List<SeasonalMilestoneEntry> SeasonalMilestones { get; set; } = new();

    [JsonPropertyName("dynamicEvents")]
    public List<DynamicEventEntry> DynamicEvents { get; set; } = new();

    [JsonPropertyName("itemGuides")]
    public List<ItemGuideEntry> ItemGuides { get; set; } = new();

    [JsonPropertyName("questGuides")]
    public List<QuestGuideEntry> QuestGuides { get; set; } = new();
}

public sealed class QuestGuideEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("titleKeywords")]
    public List<string> TitleKeywords { get; set; } = new();

    [JsonPropertyName("level1")]
    public string Level1 { get; set; } = "";

    [JsonPropertyName("level2")]
    public string Level2 { get; set; } = "";

    [JsonPropertyName("level3")]
    public string Level3 { get; set; } = "";
}

public sealed class SeasonalMilestoneEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("season")]
    public string Season { get; set; } = "";

    [JsonPropertyName("startDay")]
    public int StartDay { get; set; }

    [JsonPropertyName("endDay")]
    public int EndDay { get; set; }

    /// <summary>0 表示每年触发；>0 表示仅在前 yearMax 年触发。</summary>
    [JsonPropertyName("yearMax")]
    public int YearMax { get; set; }

    [JsonPropertyName("priority")]
    public int Priority { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("level1")]
    public string Level1 { get; set; } = "";

    [JsonPropertyName("level2")]
    public string Level2 { get; set; } = "";

    [JsonPropertyName("level3")]
    public string Level3 { get; set; } = "";
}

public sealed class DynamicEventEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("triggerKey")]
    public string TriggerKey { get; set; } = "";

    [JsonPropertyName("priority")]
    public int Priority { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("level1")]
    public string Level1 { get; set; } = "";

    [JsonPropertyName("level2")]
    public string Level2 { get; set; } = "";

    [JsonPropertyName("level3")]
    public string Level3 { get; set; } = "";
}

public sealed class ItemGuideEntry
{
    [JsonPropertyName("itemId")]
    public string ItemId { get; set; } = "";

    [JsonPropertyName("nameZh")]
    public string NameZh { get; set; } = "";

    [JsonPropertyName("nameEn")]
    public string NameEn { get; set; } = "";

    [JsonPropertyName("category")]
    public string Category { get; set; } = "";

    [JsonPropertyName("seasons")]
    public List<string> Seasons { get; set; } = new();

    [JsonPropertyName("weather")]
    public string Weather { get; set; } = "any";

    [JsonPropertyName("level1")]
    public string Level1 { get; set; } = "";

    [JsonPropertyName("level2")]
    public string Level2 { get; set; } = "";

    [JsonPropertyName("level3")]
    public string Level3 { get; set; } = "";
}
