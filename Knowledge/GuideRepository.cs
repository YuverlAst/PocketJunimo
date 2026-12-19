using System.Text.Json;

namespace PelicanPocket.Knowledge;

/// <summary>
/// 本地结构化 1.6 中文攻略库仓储，负责加载与快速索引查询。
/// 与 SMAPI/Game1 完全解耦，便于单元测试和离线验证。
/// </summary>
public sealed class GuideRepository
{
    private readonly GuideDatabase _db;
    private readonly Dictionary<string, ItemGuideEntry> _itemsById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ItemGuideEntry> _itemsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DynamicEventEntry> _eventsByTrigger = new(StringComparer.OrdinalIgnoreCase);

    public GuideRepository(GuideDatabase database)
    {
        _db = database ?? throw new ArgumentNullException(nameof(database));
        BuildIndexes();
    }

    public static GuideRepository LoadFromFile(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"找不到攻略库文件：{filePath}", filePath);

        string json = File.ReadAllText(filePath);
        return LoadFromJson(json);
    }

    public static GuideRepository LoadFromJson(string json)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        var db = JsonSerializer.Deserialize<GuideDatabase>(json, options)
            ?? throw new InvalidDataException("攻略库 JSON 解析结果为空。");
        return new GuideRepository(db);
    }

    public string Version => _db.Version;

    public IReadOnlyList<ItemGuideEntry> AllItems => _db.ItemGuides;

    public IReadOnlyList<QuestGuideEntry> AllQuestGuides => _db.QuestGuides;

    public IReadOnlyList<SeasonalMilestoneEntry> GetMilestonesForDay(string season, int dayOfMonth, int year)
    {
        string normalizedSeason = season.Trim().ToLowerInvariant();
        return _db.SeasonalMilestones
            .Where(m =>
                string.Equals(m.Season, normalizedSeason, StringComparison.OrdinalIgnoreCase) &&
                dayOfMonth >= m.StartDay &&
                dayOfMonth <= m.EndDay &&
                (m.YearMax <= 0 || year <= m.YearMax))
            .OrderByDescending(m => m.Priority)
            .ToList();
    }

    /// <summary>查询本季未来 1~lookaheadDays 天内即将到来的关键节日/节点。</summary>
    public IReadOnlyList<(SeasonalMilestoneEntry Milestone, int DaysUntil)> GetUpcomingMilestones(
        string season,
        int dayOfMonth,
        int year,
        int lookaheadDays = 7)
    {
        string normalizedSeason = season.Trim().ToLowerInvariant();
        return _db.SeasonalMilestones
            .Where(m =>
                string.Equals(m.Season, normalizedSeason, StringComparison.OrdinalIgnoreCase) &&
                m.StartDay > dayOfMonth &&
                m.StartDay <= dayOfMonth + lookaheadDays &&
                (m.YearMax <= 0 || year <= m.YearMax))
            .OrderBy(m => m.StartDay)
            .ThenByDescending(m => m.Priority)
            .Select(m => (m, m.StartDay - dayOfMonth))
            .ToList();
    }

    public DynamicEventEntry? GetDynamicEvent(string triggerKey)
    {
        return _eventsByTrigger.TryGetValue(triggerKey, out var entry) ? entry : null;
    }

    public ItemGuideEntry? FindItemGuide(string? itemIdOrQualified, string? displayName = null)
    {
        if (!string.IsNullOrWhiteSpace(itemIdOrQualified))
        {
            string bareId = StripItemQualifier(itemIdOrQualified);
            if (_itemsById.TryGetValue(bareId, out var byId))
                return byId;
        }

        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string trimmed = displayName.Trim();
            if (_itemsByName.TryGetValue(trimmed, out var byName))
                return byName;
        }

        return null;
    }

    public QuestGuideEntry? FindQuestGuide(string? questId, string? questTitle)
    {
        if (!string.IsNullOrWhiteSpace(questId))
        {
            var byId = _db.QuestGuides.FirstOrDefault(q =>
                string.Equals(q.Id, questId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (byId is not null)
                return byId;
        }

        if (!string.IsNullOrWhiteSpace(questTitle))
        {
            string title = questTitle.Trim();
            foreach (var q in _db.QuestGuides)
            {
                if (q.TitleKeywords.Any(kw =>
                    !string.IsNullOrWhiteSpace(kw) &&
                    title.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                {
                    return q;
                }
            }
        }

        return null;
    }

    public IReadOnlyList<ItemGuideEntry> FindFishForSeasonAndWeather(string season, bool isRaining)
    {
        string normalizedSeason = season.Trim().ToLowerInvariant();
        return _db.ItemGuides
            .Where(i =>
                string.Equals(i.Category, "fish", StringComparison.OrdinalIgnoreCase) &&
                i.Seasons.Any(s => string.Equals(s, normalizedSeason, StringComparison.OrdinalIgnoreCase)) &&
                (isRaining
                    ? string.Equals(i.Weather, "rain", StringComparison.OrdinalIgnoreCase)
                    : string.Equals(i.Weather, "sun", StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public static string StripItemQualifier(string rawId)
    {
        string s = rawId.Trim();
        if (s.StartsWith("(O)", StringComparison.OrdinalIgnoreCase))
            return s.Substring(3);
        int closeParen = s.IndexOf(')');
        if (s.StartsWith("(") && closeParen > 0 && closeParen < s.Length - 1)
            return s.Substring(closeParen + 1);
        return s;
    }

    private void BuildIndexes()
    {
        foreach (var item in _db.ItemGuides)
        {
            if (!string.IsNullOrWhiteSpace(item.ItemId))
                _itemsById[StripItemQualifier(item.ItemId)] = item;
            if (!string.IsNullOrWhiteSpace(item.NameZh))
                _itemsByName[item.NameZh.Trim()] = item;
            if (!string.IsNullOrWhiteSpace(item.NameEn))
                _itemsByName[item.NameEn.Trim()] = item;
        }

        foreach (var ev in _db.DynamicEvents)
        {
            if (!string.IsNullOrWhiteSpace(ev.TriggerKey))
                _eventsByTrigger[ev.TriggerKey.Trim()] = ev;
        }
    }
}
