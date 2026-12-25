using PocketJunimo.UI;
using StardewModdingAPI;

namespace PocketJunimo.Config;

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
            reset: () =>
            {
                string activeSaveKey = getConfig().GetActiveSaveKey();
                var fresh = new ModConfig();
                fresh.SetActiveSaveKey(activeSaveKey);
                setConfig(fresh);
            },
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
            tooltip: () => "在屏幕左下角显示极小像素手机图标（键鼠可直接点击打开；纯手柄玩家可按需关闭）。"
        );

        gmcm.AddBoolOption(
            mod: manifest,
            getValue: () => getConfig().EnableRemoteGiftExtract,
            setValue: val => getConfig().EnableRemoteGiftExtract = val,
            name: () => "允许全图一键提取（礼物/献祭/博物馆，默认关闭）",
            tooltip: () => "开启后：1) 在「人物」页展开 NPC 卡片可直接从箱子/冰箱取出 1 个推荐礼；2) 在「任务」页顶部可按收集包提取仓库中已齐的社区中心献祭材料，并可一键提取仓库中未捐博物馆的古物/矿物（均优先低星不浪费高星；联机客机仅限当前地图防不同步）。"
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
                "Always" => "每天弹出（精简卡片，ESC / 右键 / B 键秒关）",
                "SpecialDaysOnly" => "仅节日 / 绿雨 / 书商 / 换季等特殊日弹出",
                "Disabled" => "关闭自动弹出（仅手动呼出）",
                _ => val
            }
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => string.Join(", ", getConfig().GetActiveTrackedNpcs()),
            setValue: val =>
            {
                getConfig().SetActiveTrackedNpcs(val
                    .Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList());
            },
            name: () => "意向攻略 NPC（按当前存档独立保存）",
            tooltip: () => "逗号分隔 NPC 英文名，如 Abigail, Sebastian；按当前单人/联机存档分别隔离保存，不会串档。"
        );

        gmcm.AddSectionTitle(manifest, () => "外观与排版（保存即生效，无需手动改文件）");

        string livePreviewPreset = PhoneTheme.NormalizePresetName(getConfig().UiThemePreset);
        string livePreviewDock = getConfig().UiPanelDock;
        gmcm.OnFieldChanged(manifest, (fieldId, newValue) =>
        {
            if (string.Equals(fieldId, "UiThemePreset", StringComparison.Ordinal) && newValue is string s)
                livePreviewPreset = s;
            else if (string.Equals(fieldId, "UiPanelDock", StringComparison.Ordinal) && newValue is string d)
                livePreviewDock = d;
        });

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => PhoneTheme.NormalizePresetName(getConfig().UiThemePreset),
            setValue: val =>
            {
                getConfig().UiThemePreset = val;
                livePreviewPreset = val;
            },
            name: () => "外观主题",
            tooltip: () => "精简为 3 套风格鲜明的内置主题：「原版手账」自动适配所有 UI 美化 Mod；喜欢掌机风可选「钢蓝手机」或「浅银手机」。",
            allowedValues: new[] { "NativeWood", "SteelBlue", "SilverLight", "Custom" },
            formatAllowedValue: val => val switch
            {
                "NativeWood" => "原版手账（默认·自动适配UI美化）",
                "SteelBlue" => "钢蓝手机（经典暗壳）",
                "SilverLight" => "浅银手机（清爽亮壳）",
                "Custom" => "自定义（读取 theme.json）",
                _ => val
            },
            fieldId: "UiThemePreset"
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().UiPanelDock,
            setValue: val =>
            {
                getConfig().UiPanelDock = val;
                livePreviewDock = val;
            },
            name: () => "面板布局与停靠位置",
            tooltip: () => "「居中宽手账」类似原版暂停菜单，横向舒展；「左侧/右侧紧凑」不挡农场视野，方便随时查阅。",
            allowedValues: new[] { "center", "left", "right" },
            formatAllowedValue: val => val.ToLowerInvariant() switch
            {
                "center" => "居中宽手账（默认推荐）",
                "right" => "屏幕右侧紧凑",
                _ => "屏幕左侧紧凑"
            },
            fieldId: "UiPanelDock"
        );

        gmcm.AddComplexOption(
            mod: manifest,
            name: () => "外观与布局实时预览",
            tooltip: () => "切换上方「外观主题」或「面板布局与停靠位置」时，实时预览在游戏画面中的位置、宽度与风格。",
            draw: (b, pos) => TextWrapHelper.DrawThemeMiniPreview(b, pos, livePreviewPreset, livePreviewDock),
            beforeMenuOpened: () =>
            {
                livePreviewPreset = PhoneTheme.NormalizePresetName(getConfig().UiThemePreset);
                livePreviewDock = getConfig().UiPanelDock;
            },
            afterReset: () =>
            {
                livePreviewPreset = PhoneTheme.NormalizePresetName(getConfig().UiThemePreset);
                livePreviewDock = getConfig().UiPanelDock;
            },
            height: () => 136
        );

        gmcm.AddTextOption(
            mod: manifest,
            getValue: () => getConfig().UiFontSizePreset,
            setValue: val => getConfig().UiFontSizePreset = val,
            name: () => "界面字号档位",
            tooltip: () => "一键联动调整标题、正文与行距，适配不同分辨率与观看距离。",
            allowedValues: new[] { "Compact", "Standard", "Large" },
            formatAllowedValue: val => val switch
            {
                "Compact" => "紧凑（同屏显示更多）",
                "Standard" => "标准（推荐）",
                "Large" => "大号护眼",
                _ => val
            }
        );

        gmcm.AddNumberOption(
            mod: manifest,
            getValue: () => getConfig().UiPanelWidth,
            setValue: val => getConfig().UiPanelWidth = val,
            name: () => "面板宽度（像素）",
            tooltip: () => "调节手机宽度，默认 460。",
            min: 360,
            max: 560,
            interval: 10
        );

        gmcm.AddSectionTitle(manifest, () => "AI 深度参谋（可选，按需手动触发）");

        gmcm.AddParagraph(
            manifest,
            () => "本地晨间简报、任务库存检查、NPC 礼物与日程全部零费用离线运行。仅当你主动触发「参谋」标签中的建议按钮时，才会向下方配置的模型发起请求。"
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
            tooltip: () => "国内玩家推荐 DeepSeek / 通义千问 / Kimi / 智谱（直连）；海外模型会自动读取 Windows 系统代理。",
            allowedValues: SupportedProviders,
            formatAllowedValue: val => val switch
            {
                "DeepSeek" => "DeepSeek（推荐·国内直连）",
                "Qwen" => "通义千问（国内直连）",
                "Kimi" => "Kimi 月之暗面（国内直连）",
                "Zhipu" => "智谱清言（国内直连）",
                "Gemini" => "Google Gemini（需代理）",
                "OpenAI" => "OpenAI（需代理）",
                "Claude" => "Anthropic Claude（需代理）",
                "OpenRouter" => "OpenRouter 聚合（需代理）",
                "Ollama" => "Ollama（本机免费离线）",
                "CustomOpenAI" => "自定义兼容接口 / 中转站",
                _ => val
            }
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
            tooltip: () => "默认：DeepSeek=deepseek-chat / Gemini=gemini-3.5-flash-lite / OpenAI=gpt-6-luna / Claude=claude-haiku-5-5；也可自定义任何在服模型名。"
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
