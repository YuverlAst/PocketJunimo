using PocketJunimo.Core;

namespace PocketJunimo.AI;

public sealed record CachedAiAdvice(
    AiPromptPreset Preset,
    string Text,
    int GeneratedTimeOfDay,
    string GeneratedLocationName);

/// <summary>
/// 当日 AI 参谋建议会话缓存（按游戏日自动失效），关闭/重开手机后上次建议常驻保留，无需重复生成。
/// </summary>
public sealed class AdvisorSessionCache
{
    private readonly object _lock = new();
    private string _dayKey = "";
    private readonly Dictionary<AiPromptPreset, CachedAiAdvice> _entries = new();
    private AiPromptPreset? _lastViewedPreset;
    private bool _isLoading;
    private AiPromptPreset? _loadingPreset;

    public static string BuildDayKey(DayContextSnapshot ctx) =>
        $"{ctx.Year}-{ctx.Season}-{ctx.DayOfMonth}";

    public void EnsureDay(DayContextSnapshot ctx)
    {
        string key = BuildDayKey(ctx);
        lock (_lock)
        {
            if (!string.Equals(_dayKey, key, StringComparison.OrdinalIgnoreCase))
            {
                _dayKey = key;
                _entries.Clear();
                _lastViewedPreset = null;
                _isLoading = false;
                _loadingPreset = null;
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _dayKey = "";
            _entries.Clear();
            _lastViewedPreset = null;
            _isLoading = false;
            _loadingPreset = null;
        }
    }

    public bool TryGet(AiPromptPreset preset, out CachedAiAdvice? advice)
    {
        lock (_lock)
        {
            return _entries.TryGetValue(preset, out advice);
        }
    }

    public CachedAiAdvice? GetLastViewed()
    {
        lock (_lock)
        {
            if (_lastViewedPreset.HasValue && _entries.TryGetValue(_lastViewedPreset.Value, out var entry))
                return entry;
            return _entries.Values.FirstOrDefault();
        }
    }

    public AiPromptPreset? GetLastViewedPreset()
    {
        lock (_lock)
            return _lastViewedPreset;
    }

    public void SetLastViewedPreset(AiPromptPreset preset)
    {
        lock (_lock)
            _lastViewedPreset = preset;
    }

    public bool TryBeginLoading(AiPromptPreset preset)
    {
        lock (_lock)
        {
            if (_isLoading)
                return false;
            _isLoading = true;
            _loadingPreset = preset;
            _lastViewedPreset = preset;
            return true;
        }
    }

    public (bool isLoading, AiPromptPreset? loadingPreset) GetLoadingState()
    {
        lock (_lock)
            return (_isLoading, _loadingPreset);
    }

    public void CompleteLoading(AiPromptPreset preset, bool success, string text, int timeOfDay, string locationName)
    {
        lock (_lock)
        {
            _isLoading = false;
            _loadingPreset = null;
            if (success && !string.IsNullOrWhiteSpace(text))
            {
                _entries[preset] = new CachedAiAdvice(preset, text, timeOfDay, locationName);
                _lastViewedPreset = preset;
            }
        }
    }
}
