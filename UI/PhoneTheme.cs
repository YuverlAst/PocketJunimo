using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;

namespace PelicanPocket.UI;

/// <summary>
/// 纯数值排版指标（与 MonoGame Color 解耦，便于单元测试）。
/// </summary>
public sealed class ThemeMetrics
{
    [JsonPropertyName("panelDock")] public string PanelDock { get; set; } = "left";
    [JsonPropertyName("panelMarginX")] public int PanelMarginX { get; set; } = 28;
    [JsonPropertyName("panelWidth")] public int PanelWidth { get; set; } = 420;
    [JsonPropertyName("panelMaxHeight")] public int PanelMaxHeight { get; set; } = 490;
    [JsonPropertyName("briefingWidth")] public int BriefingWidth { get; set; } = 380;
    [JsonPropertyName("briefingMaxHeight")] public int BriefingMaxHeight { get; set; } = 360;
    [JsonPropertyName("headerScale")] public float HeaderScale { get; set; } = 0.84f;
    [JsonPropertyName("tabScale")] public float TabScale { get; set; } = 0.84f;
    [JsonPropertyName("titleScale")] public float TitleScale { get; set; } = 0.86f;
    [JsonPropertyName("bodyScale")] public float BodyScale { get; set; } = 0.82f;
    [JsonPropertyName("captionScale")] public float CaptionScale { get; set; } = 0.74f;
    [JsonPropertyName("lineSpacing")] public int LineSpacing { get; set; } = 5;
    [JsonPropertyName("blockGap")] public int BlockGap { get; set; } = 6;
    [JsonPropertyName("cardPaddingX")] public int CardPaddingX { get; set; } = 12;
    [JsonPropertyName("cardPaddingY")] public int CardPaddingY { get; set; } = 9;
    [JsonPropertyName("cardGap")] public int CardGap { get; set; } = 8;
    [JsonPropertyName("colors")] public Dictionary<string, string> Colors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 可热重载的手机界面主题（读取 assets/theme.json，按 F5 或 pp_reload 免重启生效）。
/// </summary>
public sealed class PhoneTheme
{
    public ThemeMetrics Metrics { get; private set; } = new();

    public Color ShellBody => GetColor("shellBody", new Color(46, 51, 61));
    public Color ShellOutline => GetColor("shellOutline", new Color(21, 24, 31));
    public Color ShellHighlight => GetColor("shellHighlight", new Color(76, 84, 102));
    public Color ScreenBezel => GetColor("screenBezel", new Color(27, 31, 39));
    public Color StatusBarBg => GetColor("statusBarBg", new Color(35, 40, 50));
    public Color StatusBarText => GetColor("statusBarText", new Color(232, 236, 244));
    public Color ScreenBg => GetColor("screenBg", new Color(243, 241, 234));
    public Color CardBg => GetColor("cardBg", Color.White);
    public Color CardSelectedBg => GetColor("cardSelectedBg", new Color(251, 246, 228));
    public Color CardBorder => GetColor("cardBorder", new Color(221, 216, 203));
    public Color CardDivider => GetColor("cardDivider", new Color(226, 221, 208));
    public Color TabBarBg => GetColor("tabBarBg", new Color(233, 230, 221));
    public Color TabActiveBg => GetColor("tabActiveBg", Color.White);
    public Color TabInactiveBg => GetColor("tabInactiveBg", new Color(233, 230, 221));
    public Color TabBorder => GetColor("tabBorder", new Color(201, 195, 180));
    public Color SelectedBorder => GetColor("selectedBorder", new Color(201, 138, 46));
    public Color TextPrimary => GetColor("textPrimary", new Color(37, 42, 52));
    public Color TextMuted => GetColor("textMuted", new Color(107, 114, 128));
    public Color AccentGreen => GetColor("accentGreen", new Color(47, 122, 74));
    public Color AccentBlue => GetColor("accentBlue", new Color(46, 102, 153));
    public Color AccentAlert => GetColor("accentAlert", new Color(194, 69, 51));
    public Color AccentGold => GetColor("accentGold", new Color(184, 123, 30));
    public Color HeaderText => GetColor("headerText", new Color(232, 236, 244));
    public Color FooterText => GetColor("footerText", new Color(156, 163, 178));

    private readonly Dictionary<string, Color> _parsedColors = new(StringComparer.OrdinalIgnoreCase);

    public bool TryLoadFromFile(string path, out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path))
            {
                error = $"主题文件不存在：{path}";
                return false;
            }

            string json = File.ReadAllText(path);
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            var loaded = JsonSerializer.Deserialize<ThemeMetrics>(json, options);
            if (loaded is null)
            {
                error = "theme.json 解析为空";
                return false;
            }

            Metrics = loaded;
            _parsedColors.Clear();
            foreach (var kv in loaded.Colors)
            {
                if (TryParseHex(kv.Value, out Color parsed))
                    _parsedColors[kv.Key] = parsed;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private Color GetColor(string key, Color fallback)
        => _parsedColors.TryGetValue(key, out Color c) ? c : fallback;

    public static bool TryParseHex(string? hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        string s = hex.Trim().TrimStart('#');
        if (s.Length == 6 &&
            byte.TryParse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            color = new Color(r, g, b);
            return true;
        }

        if (s.Length == 8 &&
            byte.TryParse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r2) &&
            byte.TryParse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g2) &&
            byte.TryParse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b2) &&
            byte.TryParse(s.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte a2))
        {
            color = new Color(r2, g2, b2, a2);
            return true;
        }

        return false;
    }
}
