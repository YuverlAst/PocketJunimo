using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;

namespace PocketJunimo.UI;

/// <summary>
/// 纯数值排版指标（与 MonoGame Color 解耦，便于单元测试）。
/// </summary>
public sealed class ThemeMetrics
{
    [JsonPropertyName("panelDock")] public string PanelDock { get; set; } = "left";
    [JsonPropertyName("panelMarginX")] public int PanelMarginX { get; set; } = 28;
    [JsonPropertyName("panelWidth")] public int PanelWidth { get; set; } = 460;
    [JsonPropertyName("panelMaxHeight")] public int PanelMaxHeight { get; set; } = 640;
    [JsonPropertyName("briefingWidth")] public int BriefingWidth { get; set; } = 420;
    [JsonPropertyName("briefingMaxHeight")] public int BriefingMaxHeight { get; set; } = 460;
    [JsonPropertyName("headerScale")] public float HeaderScale { get; set; } = 0.84f;
    [JsonPropertyName("tabScale")] public float TabScale { get; set; } = 0.84f;
    [JsonPropertyName("titleScale")] public float TitleScale { get; set; } = 0.86f;
    [JsonPropertyName("bodyScale")] public float BodyScale { get; set; } = 0.82f;
    [JsonPropertyName("captionScale")] public float CaptionScale { get; set; } = 0.74f;
    [JsonPropertyName("lineSpacing")] public int LineSpacing { get; set; } = 5;
    [JsonPropertyName("blockGap")] public int BlockGap { get; set; } = 8;
    [JsonPropertyName("cardPaddingX")] public int CardPaddingX { get; set; } = 14;
    [JsonPropertyName("cardPaddingY")] public int CardPaddingY { get; set; } = 11;
    [JsonPropertyName("cardGap")] public int CardGap { get; set; } = 10;
    [JsonPropertyName("colors")] public Dictionary<string, string> Colors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 可热重载的手机界面主题（读取 assets/theme.json，按 F5 或 pj_reload 免重启生效）。
/// </summary>
public sealed class PhoneTheme
{
    public ThemeMetrics Metrics { get; private set; } = new();
    /// <summary>是否启用星露谷原生背包/菜单木框风格（使用 Game1.menuTexture 9-slice 绘制，自动继承 UI 美化 Mod）。</summary>
    public bool IsNativeWoodStyle { get; private set; }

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
             panelDock.Equals("right", StringComparison.OrdinalIgnoreCase) ||
             panelDock.Equals("center", StringComparison.OrdinalIgnoreCase)))
        {
            Metrics.PanelDock = panelDock.ToLowerInvariant();
        }

        if (panelWidth >= 320 && panelWidth <= 600)
        {
            Metrics.PanelWidth = Math.Clamp(panelWidth, 360, 560);
            Metrics.BriefingWidth = Math.Clamp(Metrics.PanelWidth - 36, 360, 500);
        }

        switch ((fontSizePreset ?? "").Trim().ToLowerInvariant())
        {
            case "compact":
                Metrics.HeaderScale = 0.74f;
                Metrics.TabScale = 0.72f;
                Metrics.TitleScale = 0.78f;
                Metrics.BodyScale = 0.73f;
                Metrics.CaptionScale = 0.68f;
                Metrics.LineSpacing = 4;
                Metrics.BlockGap = 6;
                Metrics.CardPaddingX = 12;
                Metrics.CardPaddingY = 9;
                Metrics.CardGap = 8;
                break;
            case "large":
                Metrics.HeaderScale = 0.82f;
                Metrics.TabScale = 0.80f;
                Metrics.TitleScale = 0.90f;
                Metrics.BodyScale = 0.84f;
                Metrics.CaptionScale = 0.78f;
                Metrics.LineSpacing = 6;
                Metrics.BlockGap = 9;
                Metrics.CardPaddingX = 16;
                Metrics.CardPaddingY = 12;
                Metrics.CardGap = 11;
                break;
            case "standard":
                Metrics.HeaderScale = 0.78f;
                Metrics.TabScale = 0.76f;
                Metrics.TitleScale = 0.84f;
                Metrics.BodyScale = 0.78f;
                Metrics.CaptionScale = 0.72f;
                Metrics.LineSpacing = 5;
                Metrics.BlockGap = 8;
                Metrics.CardPaddingX = 14;
                Metrics.CardPaddingY = 11;
                Metrics.CardGap = 10;
                break;
        }

        IsNativeWoodStyle = IsNativeWoodPreset(themePreset);

        var presetColors = GetPresetPalette(themePreset);
        if (presetColors is not null)
        {
            foreach (var kv in presetColors)
                Metrics.Colors[kv.Key] = kv.Value;
            RebuildParsedColors(Metrics.Colors);
        }
    }

    public static string NormalizePresetName(string? themePreset)
    {
        return (themePreset ?? "").Trim().ToLowerInvariant() switch
        {
            "nativewood" or "warmwood" => "NativeWood",
            "steelblue" or "charcoal" => "SteelBlue",
            "silverlight" => "SilverLight",
            "custom" => "Custom",
            _ => "NativeWood"
        };
    }

    public static bool IsNativeWoodPreset(string? themePreset)
        => string.Equals(NormalizePresetName(themePreset), "NativeWood", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyDictionary<string, string>? GetPresetPalette(string? themePreset)
    {
        return NormalizePresetName(themePreset).ToLowerInvariant() switch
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
            "nativewood" => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["shellBody"] = "#C67F3C",
                ["shellOutline"] = "#5B2B14",
                ["shellHighlight"] = "#F0B86E",
                ["screenBezel"] = "#8F5223",
                ["statusBarBg"] = "#E2B97B",
                ["statusBarText"] = "#3B1A0A",
                ["screenBg"] = "#F4CE8B",
                ["cardBg"] = "#FFF6E3",
                ["cardSelectedBg"] = "#FFFBF0",
                ["cardBorder"] = "#9E6B3B",
                ["cardDivider"] = "#B5834E",
                ["tabBarBg"] = "#E2B97B",
                ["tabActiveBg"] = "#FFF6E3",
                ["tabInactiveBg"] = "#CFA265",
                ["tabBorder"] = "#7C4920",
                ["selectedBorder"] = "#9A4A14",
                ["textTitle"] = "#3B1A0A",
                ["textPrimary"] = "#452310",
                ["textMuted"] = "#734D2E",
                ["accentGreen"] = "#3D612B",
                ["accentBlue"] = "#3A546B",
                ["accentAlert"] = "#993224",
                ["accentGold"] = "#854F14",
                ["accentPurple"] = "#5B406E"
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
