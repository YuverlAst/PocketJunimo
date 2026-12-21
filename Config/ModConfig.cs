using PocketJunimo.AI;
using StardewModdingAPI.Utilities;

namespace PocketJunimo.Config;

public enum MorningPopupMode
{
    Always,
    SpecialDaysOnly,
    Disabled
}

public sealed class ModConfig : IAiSettings
{
    /// <summary>
    /// 默认同时支持键盘（F2）、手柄单按右摇杆下压（RightStick）以及手柄组合键（LB + 手柄 Y）。
    /// 注意：SMAPI 中手柄 Y 必须写 ControllerY，写 Y 会被解析成键盘 Y。
    /// </summary>
    public const string DefaultToggleKeybinds = "F2, RightStick, LeftShoulder + ControllerY";

    public KeybindList TogglePhoneKeys { get; set; } = KeybindList.Parse(DefaultToggleKeybinds);

    /// <summary>是否在屏幕角落显示一个极简像素小手机图标（方便键鼠点击，可关闭）。</summary>
    public bool ShowCornerBadge { get; set; } = true;

    /// <summary>是否允许在「人物」页从全图箱子/冰箱一键提取 1 个推荐礼物到背包（默认关闭，开启后生效，自动避开慎送品）。</summary>
    public bool EnableRemoteGiftExtract { get; set; } = false;

    /// <summary>每天醒来时的晨间推送策略：Always / SpecialDaysOnly / Disabled。</summary>
    public string MorningPopupMode { get; set; } = nameof(Config.MorningPopupMode.Always);

    /// <summary>意向攻略 NPC 英文内部名列表（如 Abigail, Sebastian），可在游戏内人物页直接点选。</summary>
    public List<string> TrackedNpcs { get; set; } = new();

    /// <summary>当前锁定的任务标识（ID 或标题）。</summary>
    public string PinnedQuestKey { get; set; } = "";

    /// <summary>界面外观主题：NativeWood（原版手账，默认）/ SteelBlue / SilverLight / Custom。</summary>
    public string UiThemePreset { get; set; } = "NativeWood";

    /// <summary>面板布局与停靠位置：center（居中宽手账，默认）/ left / right。</summary>
    public string UiPanelDock { get; set; } = "center";

    /// <summary>界面字号档位：Compact / Standard / Large。</summary>
    public string UiFontSizePreset { get; set; } = "Standard";

    /// <summary>手机面板宽度（像素，360~560）。</summary>
    public int UiPanelWidth { get; set; } = 460;

    /// <summary>是否启用可选的多模型 AI 深度参谋（仅手动点击触发，平时 0 消耗）。</summary>
    public bool AiEnabled { get; set; } = true;

    /// <summary>AI 提供商预设：DeepSeek / OpenAI / Gemini / Claude / Qwen / Kimi / Zhipu / OpenRouter / Ollama / CustomOpenAI。</summary>
    public string AiProvider { get; set; } = "DeepSeek";

    /// <summary>API 密钥（仅存本地 config.json，勿分享给他人）。</summary>
    public string AiApiKey { get; set; } = "";

    /// <summary>可选自定义 BaseUrl（留空则使用所选提供商官方默认地址；填中转地址可覆盖）。</summary>
    public string AiBaseUrl { get; set; } = "";

    /// <summary>可选代理地址（如 http://127.0.0.1:10808；留空自动读取 Windows 系统代理）。</summary>
    public string AiProxyUrl { get; set; } = "";

    /// <summary>可选自定义模型名（留空则使用所选提供商的推荐性价比模型）。</summary>
    public string AiModel { get; set; } = "";

    /// <summary>AI 单次回答最大输出 Token 数，控制简短克制并节省费用。</summary>
    public int AiMaxTokens { get; set; } = 450;

    /// <summary>AI 请求超时时间（秒）。</summary>
    public int AiTimeoutSeconds { get; set; } = 25;

    public MorningPopupMode GetMorningPopupModeEnum()
    {
        return Enum.TryParse<MorningPopupMode>(this.MorningPopupMode, ignoreCase: true, out var parsed)
            ? parsed
            : Config.MorningPopupMode.Always;
    }

    public bool IsNpcTracked(string internalName)
    {
        return this.TrackedNpcs.Any(n => string.Equals(n, internalName, StringComparison.OrdinalIgnoreCase));
    }

    public bool ToggleTrackedNpc(string internalName)
    {
        int idx = this.TrackedNpcs.FindIndex(n => string.Equals(n, internalName, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            this.TrackedNpcs.RemoveAt(idx);
            return false;
        }

        this.TrackedNpcs.Add(internalName);
        return true;
    }
}
