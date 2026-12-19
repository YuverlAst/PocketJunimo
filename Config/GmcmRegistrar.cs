using StardewModdingAPI;

namespace PelicanPocket.Config;

public static class GmcmRegistrar
{
    public static readonly string[] SupportedProviders =
    {
        "DeepSeek",
        "OpenAI",
        "Gemini",
        "Claude",
        "Qwen",
        "Kimi",
        "Zhipu",
        "OpenRouter",
        "Ollama",
        "CustomOpenAI"
    };

    public static void RegisterIfAvailable(
        IModHelper helper,
        IManifest manifest,
        Func<ModConfig> getConfig,
        Action<ModConfig> setConfig,
        Action saveConfig)
    {
        var gmcm = helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (gmcm is null)
            return;

        gmcm.Register(
            mod: manifest,
            reset: () => setConfig(new ModConfig()),
            save: saveConfig
        );

        gmcm.AddSectionTitle(manifest, () => "基础操作（手柄 + 键鼠双模）");

        gmcm.AddKeybindList(
            mod: manifest,
            getValue: () => getConfig().TogglePhoneKeys,
            setValue: val => getConfig().TogglePhoneKeys = val,
            name: () => "掏出 / 收起快捷键",
            tooltip: () => "默认支持键盘 F2、手柄按压右摇杆(RightStick) 及 LB + 手柄Y(ControllerY)，可自由修改。"
        );

        gmcm.AddBoolOption(
            mod: manifest,
            getValue: () => getConfig().ShowCornerBadge,
            setValue: val => getConfig().ShowCornerBadge = val,
            name: () => "显示角落极简小图标",
            tooltip: () => "在屏幕右下角显示一个极小的像素手机图标，方便鼠标点击打开。"
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().MorningPopupMode,
            setValue: val => getConfig().MorningPopupMode = val,
            name: () => "每日晨间推送模式",
            tooltip: () => "决定每天醒来时是否自动弹出精简晨间卡片。",
            allowedValues: new[] { "Always", "SpecialDaysOnly", "Disabled" },
            formatAllowedValue: val => val switch
            {
                "Always" => "每天弹出（精简卡片，B 键秒关）",
                "SpecialDaysOnly" => "仅节日 / 绿雨 / 书商 / 换季等特殊日弹出",
                "Disabled" => "关闭自动弹出（仅手动呼出）",
                _ => val
            }
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => string.Join(", ", getConfig().TrackedNpcs),
            setValue: val =>
            {
                getConfig().TrackedNpcs = val
                    .Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            },
            name: () => "意向攻略 NPC（也可在游戏内人物页直接勾选）",
            tooltip: () => "逗号分隔 NPC 英文名，如 Abigail, Sebastian；更推荐直接在游戏内人物标签页点选关注。"
        );

        gmcm.AddSectionTitle(manifest, () => "AI 深度参谋（可选，按需手动触发）");

        gmcm.AddParagraph(
            manifest,
            () => "本地晨间简报、任务库存检查、NPC 礼物与日程全部零费用离线运行。仅当你主动点击「参谋」标签中的建议按钮时，才会向下方配置的模型发起请求。"
        );

        gmcm.AddBoolOption(
            mod: manifest,
            getValue: () => getConfig().AiEnabled,
            setValue: val => getConfig().AiEnabled = val,
            name: () => "启用 AI 深度参谋",
            tooltip: () => "关闭后将完全禁止对外网络请求。"
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().AiProvider,
            setValue: val => getConfig().AiProvider = val,
            name: () => "AI 模型提供商",
            tooltip: () => "原生支持 OpenAI 兼容协议、Google Gemini 与 Anthropic Claude。",
            allowedValues: SupportedProviders
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().AiApiKey,
            setValue: val => getConfig().AiApiKey = val.Trim(),
            name: () => "API Key",
            tooltip: () => "仅保存在你本机 Mod 目录下的 config.json 中（Ollama 本地模型可留空）。"
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().AiModel,
            setValue: val => getConfig().AiModel = val.Trim(),
            name: () => "模型名称（留空用推荐默认）",
            tooltip: () => "默认：DeepSeek=deepseek-flash / Gemini=gemini-3.5-flash-lite / OpenAI=gpt-6-luna / Claude=claude-haiku-5-5；也可自定义任何在服模型名。"
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().AiBaseUrl,
            setValue: val => getConfig().AiBaseUrl = val.Trim(),
            name: () => "自定义 Base URL（留空用官方地址）",
            tooltip: () => "使用中转站或本地 Ollama 时填写完整基础地址。"
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().AiProxyUrl,
            setValue: val => getConfig().AiProxyUrl = val.Trim(),
            name: () => "代理地址（留空自动读系统代理）",
            tooltip: () => "如 http://127.0.0.1:10808；留空会自动读取 Windows 系统代理设置，海外模型直连更稳。"
        );

        gmcm.AddNumberOption(
            mod: manifest,
            getValue: () => getConfig().AiMaxTokens,
            setValue: val => getConfig().AiMaxTokens = val,
            name: () => "单次最大回复 Token",
            tooltip: () => "保持回答简短克制并控制费用，建议 300~600。",
            min: 150,
            max: 1200,
            interval: 50
        );

        gmcm.AddNumberOption(
            mod: manifest,
            getValue: () => getConfig().AiTimeoutSeconds,
            setValue: val => getConfig().AiTimeoutSeconds = val,
            name: () => "请求超时（秒）",
            min: 10,
            max: 60,
            interval: 5
        );
    }
}
