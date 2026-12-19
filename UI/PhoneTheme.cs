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

    public Color ShellBody => GetColor("shellBody", new Color(78, 92, 114));
    public Color ShellOutline => GetColor("shellOutline", new Color(35, 43, 56));
    public Color ShellHighlight => GetColor("shellHighlight", new Color(132, 148, 174));
    public Color ScreenBezel => GetColor("screenBezel", new Color(51, 62, 80));
    public Color StatusBarBg => GetColor("statusBarBg", new Color(56, 76, 104));
    public Color StatusBarText => GetColor("statusBarText", new Color(244, 247, 252));
    public Color ScreenBg => GetColor("screenBg", new Color(245, 243, 236));
    public Color CardBg => GetColor("cardBg", Color.White);
    public Color CardSelectedBg => GetColor("cardSelectedBg", new Color(255, 248, 231));
    public Color CardBorder => GetColor("cardBorder", new Color(223, 217, 203));
    public Color CardDivider => GetColor("cardDivider", new Color(230, 224, 210));
    public Color TabBarBg => GetColor("tabBarBg", new Color(236, 232, 222));
    public Color TabActiveBg => GetColor("tabActiveBg", Color.White);
    public Color TabInactiveBg => GetColor("tabInactiveBg", new Color(236, 232, 222));
    public Color TabBorder => GetColor("tabBorder", new Color(204, 197, 181));
    public Color SelectedBorder => GetColor("selectedBorder", new Color(212, 138, 39));
    public Color TextTitle => GetColor("textTitle", new Color(38, 75, 99));
    public Color TextPrimary => GetColor("textPrimary", new Color(74, 70, 64));
    public Color TextMuted => GetColor("textMuted", new Color(123, 118, 108));
    public Color AccentGreen => GetColor("accentGreen", new Color(38, 122, 75));
    public Color AccentBlue => GetColor("accentBlue", new Color(40, 106, 158));
    public Color AccentAlert => GetColor("accentAlert", new Color(200, 70, 55));
    public Color AccentGold => GetColor("accentGold", new Color(181, 114, 20));
    public Color AccentPurple => GetColor("accentPurple", new Color(99, 75, 158));
    public Color HeaderText => GetColor("headerText", new Color(244, 247, 252));
    public Color FooterText => GetColor("footerText", new Color(156, 166, 184));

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
            RebuildParsedColors(loaded.Colors);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// 将玩家在 GMCM 中选择的配色预设、停靠方向、字号档位与面板宽度覆盖到当前主题。
    /// 若选择 Custom，则完整保留 assets/theme.json 中的配色方案。
    /// </summary>
    public void ApplyUserOverrides(string? themePreset, string? panelDock, string? fontSizePreset, int panelWidth)
    {
        if (!string.IsNullOrWhiteSpace(panelDock) &&
            (panelDock.Equals("left", StringComparison.OrdinalIgnoreCase) ||
             panelDock.Equals("right", StringComparison.OrdinalIgnoreCase)))
        {
            Metrics.PanelDock = panelDock.ToLowerInvariant();
        }

        if (panelWidth >= 320 && panelWidth <= 560)
        {
            Metrics.PanelWidth = Math.Clamp(panelWidth, 360, 480);
            Metrics.BriefingWidth = Math.Clamp(Metrics.PanelWidth - 30, 340, 440);
        }

        switch ((fontSizePreset ?? "").Trim().ToLowerInvariant())
        {
            case "compact":
                Metrics.HeaderScale = 0.74f;
                Metrics.TabScale = 0.74f;
                Metrics.TitleScale = 0.78f;
                Metrics.BodyScale = 0.74f;
                Metrics.CaptionScale = 0.68f;
                Metrics.LineSpacing = 4;
                break;
            case "large":
                Metrics.HeaderScale = 0.82f;
                Metrics.TabScale = 0.82f;
                Metrics.TitleScale = 0.90f;
                Metrics.BodyScale = 0.86f;
                Metrics.CaptionScale = 0.78f;
                Metrics.LineSpacing = 6;
                break;
            case "standard":
                Metrics.HeaderScale = 0.78f;
                Metrics.TabScale = 0.78f;
                Metrics.TitleScale = 0.84f;
                Metrics.BodyScale = 0.80f;
                Metrics.CaptionScale = 0.72f;
                Metrics.LineSpacing = 5;
                break;
        }

        var presetColors = GetPresetPalette(themePreset);
        if (presetColors is not null)
        {
            foreach (var kv in presetColors)
                Metrics.Colors[kv.Key] = kv.Value;
            RebuildParsedColors(Metrics.Colors);
        }
    }

    public static IReadOnlyDictionary<string, string>? GetPresetPalette(string? themePreset)
    {
        return (themePreset ?? "").Trim().ToLowerInvariant() switch
        {
            "steelblue" => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["shellBody"] = "#4E5C72",
                ["shellOutline"] = "#232B38",
                ["shellHighlight"] = "#8494AE",
                ["screenBezel"] = "#333E50",
                ["statusBarBg"] = "#384C68",
                ["statusBarText"] = "#F4F7FC",
                ["screenBg"] = "#F5F3EC",
                ["cardBg"] = "#FFFFFF",
                ["cardSelectedBg"] = "#FFF8E7",
                ["cardBorder"] = "#DFD9CB",
                ["cardDivider"] = "#E6E0D2",
                ["tabBarBg"] = "#ECE8DE",
                ["tabActiveBg"] = "#FFFFFF",
                ["tabInactiveBg"] = "#ECE8DE",
                ["tabBorder"] = "#CCC5B5",
                ["selectedBorder"] = "#D48A27",
                ["textTitle"] = "#264B63",
                ["textPrimary"] = "#4A4640",
                ["textMuted"] = "#7B766C",
                ["accentGreen"] = "#267A4B",
                ["accentBlue"] = "#286A9E",
                ["accentAlert"] = "#C84637",
                ["accentGold"] = "#B57214",
                ["accentPurple"] = "#634B9E"
            },
            "charcoal" => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["shellBody"] = "#343A46",
                ["shellOutline"] = "#181C24",
                ["shellHighlight"] = "#5A6378",
                ["screenBezel"] = "#212630",
                ["statusBarBg"] = "#282E3A",
                ["statusBarText"] = "#EDF1F8",
                ["screenBg"] = "#F4F2EB",
                ["cardBg"] = "#FFFFFF",
                ["cardSelectedBg"] = "#FDF6E3",
                ["cardBorder"] = "#DDD7C9",
                ["cardDivider"] = "#E4DFD2",
                ["tabBarBg"] = "#EAE6DC",
                ["tabActiveBg"] = "#FFFFFF",
                ["tabInactiveBg"] = "#EAE6DC",
                ["tabBorder"] = "#C9C3B4",
                ["selectedBorder"] = "#CF8A2A",
                ["textTitle"] = "#264B63",
                ["textPrimary"] = "#46433E",
                ["textMuted"] = "#78736A",
                ["accentGreen"] = "#267A4B",
                ["accentBlue"] = "#286A9E",
                ["accentAlert"] = "#C84637",
                ["accentGold"] = "#B57214",
                ["accentPurple"] = "#634B9E"
            },
            "silverlight" => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["shellBody"] = "#C7D0DC",
                ["shellOutline"] = "#596578",
                ["shellHighlight"] = "#EEF3F9",
                ["screenBezel"] = "#8D99AC",
                ["statusBarBg"] = "#4C627D",
                ["statusBarText"] = "#F7FAFF",
                ["screenBg"] = "#F7F8FA",
                ["cardBg"] = "#FFFFFF",
                ["cardSelectedBg"] = "#FFF9EA",
                ["cardBorder"] = "#DCE2EB",
                ["cardDivider"] = "#E5EAF2",
                ["tabBarBg"] = "#EDF1F6",
                ["tabActiveBg"] = "#FFFFFF",
                ["tabInactiveBg"] = "#EDF1F6",
                ["tabBorder"] = "#CBD3DF",
                ["selectedBorder"] = "#D68A24",
                ["textTitle"] = "#234E6E",
                ["textPrimary"] = "#424852",
                ["textMuted"] = "#757E8C",
                ["accentGreen"] = "#247A4C",
                ["accentBlue"] = "#246DA6",
                ["accentAlert"] = "#CC4738",
                ["accentGold"] = "#B87314",
                ["accentPurple"] = "#664BA6"
            },
            "warmwood" => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["shellBody"] = "#8C6342",
                ["shellOutline"] = "#4A311D",
                ["shellHighlight"] = "#B88B63",
                ["screenBezel"] = "#5E4028",
                ["statusBarBg"] = "#6B4A2E",
                ["statusBarText"] = "#FFF7EA",
                ["screenBg"] = "#F7F1E3",
                ["cardBg"] = "#FFFDF7",
                ["cardSelectedBg"] = "#FFF4D6",
                ["cardBorder"] = "#DFCFAF",
                ["cardDivider"] = "#E8DBBF",
                ["tabBarBg"] = "#EFE5CE",
                ["tabActiveBg"] = "#FFFDF7",
                ["tabInactiveBg"] = "#EFE5CE",
                ["tabBorder"] = "#D2BE98",
                ["selectedBorder"] = "#C97D1E",
                ["textTitle"] = "#6A3E1D",
                ["textPrimary"] = "#4E4135",
                ["textMuted"] = "#837261",
                ["accentGreen"] = "#2F7845",
                ["accentBlue"] = "#2D6996",
                ["accentAlert"] = "#C24432",
                ["accentGold"] = "#B06D14",
                ["accentPurple"] = "#6C4C96"
            },
            _ => null
        };
    }

    private void RebuildParsedColors(IDictionary<string, string> colors)
    {
        _parsedColors.Clear();
        foreach (var kv in colors)
        {
            if (TryParseHex(kv.Value, out Color parsed))
                _parsedColors[kv.Key] = parsed;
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
