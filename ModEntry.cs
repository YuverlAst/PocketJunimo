using PocketJunimo.AI;
using PocketJunimo.Config;
using PocketJunimo.Core;
using PocketJunimo.Knowledge;
using PocketJunimo.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace PocketJunimo;

/// <summary>
/// PocketJunimo（《随身祝尼魔》）SMAPI 入口。
/// </summary>
public sealed class ModEntry : Mod
{
    private ModConfig _config = new();
    private readonly PhoneTheme _theme = new();
    private GuideRepository? _guide;
    private AdvisorRuleEngine? _ruleEngine;
    private GameStateReader? _stateReader;
    private MultiModelAiClient? _aiClient;
    private readonly AdvisorSessionCache _aiCache = new();
    private readonly CornerPhoneBadge _cornerBadge = new();

    private bool _hasSpecialAlertToday;
    private bool _pendingMorningPopup;
    private int _morningDelayTicks;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        MigrateLegacyBrokenGamepadBind();

        _aiClient = new MultiModelAiClient();
        ReloadAssets(logResult: true);

        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.Input.ButtonsChanged += OnButtonsChanged;
        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.Display.RenderedHud += OnRenderedHud;

        // 调试与免重启热重载控制台命令
        helper.ConsoleCommands.Add("pj_reload", "免重启热重载 PocketJunimo 的主题(theme.json)与攻略库(guide-1.6.zh.json)。", OnCmdReload);
        helper.ConsoleCommands.Add("pj_open", "立即打开随身祝尼魔主界面。", (_, _) =>
        {
            if (Context.IsWorldReady) OpenFullPhone();
        });
        helper.ConsoleCommands.Add("pj_morning", "立即重演今日晨间推送卡片（方便免睡觉调试 UI）。", (_, _) =>
        {
            if (Context.IsWorldReady) OpenMorningBriefing();
        });
        helper.ConsoleCommands.Add("pj_debug_npc", "打印指定 NPC 的实时坐标、门禁与日程卧室判定（如 pj_debug_npc Abigail）。", (_, args) =>
        {
            if (!Context.IsWorldReady || _stateReader is null)
                return;
            string name = args.Length > 0 ? args[0] : "Abigail";
            this.Monitor.Log(_stateReader.BuildNpcDebugReport(name), LogLevel.Info);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _aiClient?.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>
    /// 自动修复早期版本把手柄 Y 误写成键盘 Y ("LeftShoulder + Y") 的已生成 config.json。
    /// </summary>
    private void MigrateLegacyBrokenGamepadBind()
    {
        string raw = _config.TogglePhoneKeys.ToString();
        if (raw.Contains("LeftShoulder + Y", StringComparison.OrdinalIgnoreCase) &&
            !raw.Contains("ControllerY", StringComparison.OrdinalIgnoreCase))
        {
            _config.TogglePhoneKeys = KeybindList.Parse(ModConfig.DefaultToggleKeybinds);
            this.Helper.WriteConfig(_config);
            this.Monitor.Log("已自动修复旧版手柄快捷键（Y -> ControllerY，并新增 RightStick）。", LogLevel.Info);
        }
    }

    private void ReloadAssets(bool logResult = false)
    {
        string themePath = Path.Combine(this.Helper.DirectoryPath, "assets", "theme.json");
        if (_theme.TryLoadFromFile(themePath, out string? themeErr))
        {
            if (logResult)
                this.Monitor.Log("已加载主题配置 assets/theme.json。", LogLevel.Info);
        }
        else if (!string.IsNullOrEmpty(themeErr))
        {
            this.Monitor.Log($"加载主题失败，将使用内置默认值：{themeErr}", LogLevel.Warn);
        }

        _theme.ApplyUserOverrides(
            _config.UiThemePreset,
            _config.UiPanelDock,
            _config.UiFontSizePreset,
            _config.UiPanelWidth);

        string guidePath = Path.Combine(this.Helper.DirectoryPath, "assets", "guide-1.6.zh.json");
        try
        {
            _guide = GuideRepository.LoadFromFile(guidePath);
            if (logResult)
                this.Monitor.Log($"已加载 1.6 攻略库（版本 {_guide.Version}，收录物品 {_guide.AllItems.Count} 项）。", LogLevel.Info);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"加载攻略库失败，将回退到空白规则库：{ex.Message}", LogLevel.Warn);
            _guide = new GuideRepository(new GuideDatabase());
        }

        _ruleEngine = new AdvisorRuleEngine(_guide);
        _stateReader = new GameStateReader(_guide);
    }

    private void OnCmdReload(string command, string[] args)
    {
        ReloadAssets(logResult: true);
        if (Game1.activeClickableMenu is PocketPhoneMenu)
            OpenFullPhone();
        else if (Game1.activeClickableMenu is MorningBriefingMenu)
            OpenMorningBriefing();
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        GmcmRegistrar.RegisterIfAvailable(
            this.Helper,
            this.ModManifest,
            getConfig: () => _config,
            setConfig: cfg => _config = cfg,
            saveConfig: SaveConfig);
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        if (!Context.IsWorldReady || _ruleEngine is null || _stateReader is null)
            return;

        _aiCache.Clear();
        var (_, tips, _, npcs) = CaptureFullSnapshot();
        var tracked = npcs.Where(n => n.IsTracked || n.IsBirthdayToday).ToList();
        _hasSpecialAlertToday = _ruleEngine.HasSpecialAlert(tips, tracked);

        var mode = _config.GetMorningPopupModeEnum();
        bool shouldPopup = mode == MorningPopupMode.Always
            || (mode == MorningPopupMode.SpecialDaysOnly && _hasSpecialAlertToday);

        if (shouldPopup)
        {
            _pendingMorningPopup = true;
            _morningDelayTicks = 25;
        }
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        _aiCache.Clear();
        _pendingMorningPopup = false;
        _morningDelayTicks = 0;
        _hasSpecialAlertToday = false;
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!_pendingMorningPopup || !Context.IsWorldReady)
            return;

        if (_morningDelayTicks > 0)
        {
            _morningDelayTicks--;
            return;
        }

        if (!Context.IsPlayerFree || Game1.activeClickableMenu is not null || Game1.eventUp)
            return;

        _pendingMorningPopup = false;
        OpenMorningBriefing();
    }

    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        if (!_config.TogglePhoneKeys.JustPressed())
            return;

        // 主动抑制触发键（尤其是 LB + ControllerY 中的 ControllerY），防止顺带弹出原版背包菜单
        this.Helper.Input.SuppressActiveKeybinds(_config.TogglePhoneKeys);

        if (Game1.activeClickableMenu is PocketPhoneMenu or MorningBriefingMenu)
        {
            Game1.playSound("bigDeSelect");
            Game1.activeClickableMenu.exitThisMenuNoSound();
            return;
        }

        if (Context.IsPlayerFree && Game1.activeClickableMenu is null)
        {
            OpenFullPhone();
        }
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        // 菜单打开时由 SMAPI 原生统一拦截全部手柄按键并 Suppress，
        // 彻底绕过星露谷内部对虚拟鼠标坐标/菜单按键的混乱转发，做到全场景零失效、零连跳
        if (Game1.activeClickableMenu is PocketPhoneMenu phoneMenu)
        {
            switch (e.Button)
            {
                case SButton.LeftShoulder:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadTabStep(-1);
                    return;
                case SButton.RightShoulder:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadTabStep(1);
                    return;
                case SButton.DPadUp:
                case SButton.LeftThumbstickUp:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadMoveSelection(-1);
                    return;
                case SButton.DPadDown:
                case SButton.LeftThumbstickDown:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadMoveSelection(1);
                    return;
                case SButton.ControllerA:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadPrimaryAction();
                    return;
                case SButton.ControllerX:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadSecondaryAction();
                    return;
                case SButton.ControllerB:
                case SButton.ControllerStart:
                case SButton.ControllerBack:
                    this.Helper.Input.Suppress(e.Button);
                    phoneMenu.TriggerGamepadClose();
                    return;
            }
        }
        else if (Game1.activeClickableMenu is MorningBriefingMenu briefingMenu)
        {
            switch (e.Button)
            {
                case SButton.LeftShoulder:
                    this.Helper.Input.Suppress(e.Button);
                    briefingMenu.TriggerGamepadCycleNpc(-1);
                    return;
                case SButton.RightShoulder:
                case SButton.ControllerX:
                    this.Helper.Input.Suppress(e.Button);
                    briefingMenu.TriggerGamepadCycleNpc(1);
                    return;
                case SButton.DPadLeft:
                case SButton.LeftThumbstickLeft:
                    this.Helper.Input.Suppress(e.Button);
                    briefingMenu.TriggerGamepadFocusButton(0);
                    return;
                case SButton.DPadRight:
                case SButton.LeftThumbstickRight:
                    this.Helper.Input.Suppress(e.Button);
                    briefingMenu.TriggerGamepadFocusButton(1);
                    return;
                case SButton.ControllerA:
                    this.Helper.Input.Suppress(e.Button);
                    briefingMenu.TriggerGamepadPrimaryAction();
                    return;
                case SButton.ControllerB:
                case SButton.ControllerStart:
                case SButton.ControllerBack:
                    this.Helper.Input.Suppress(e.Button);
                    briefingMenu.TriggerGamepadClose();
                    return;
            }
        }

        if (!_config.ShowCornerBadge)
            return;

        if (e.Button != SButton.MouseLeft)
            return;

        if (!Context.IsPlayerFree || Game1.activeClickableMenu is not null || Game1.eventUp)
            return;

        int mx = Game1.getMouseX(ui_scale: true);
        int my = Game1.getMouseY(ui_scale: true);
        if (_cornerBadge.ContainsPoint(mx, my))
        {
            this.Helper.Input.Suppress(SButton.MouseLeft);
            OpenFullPhone();
        }
    }

    private void OnRenderedHud(object? sender, RenderedHudEventArgs e)
    {
        if (!Context.IsWorldReady || !_config.ShowCornerBadge)
            return;

        if (!Context.IsPlayerFree || Game1.activeClickableMenu is not null || Game1.eventUp || Game1.IsFading())
            return;

        _cornerBadge.Draw(e.SpriteBatch, _hasSpecialAlertToday, _theme);
    }

    private void OpenMorningBriefing()
    {
        var (ctx, tips, quests, npcs) = CaptureFullSnapshot();
        Game1.activeClickableMenu = new MorningBriefingMenu(
            _theme,
            () => ReloadAssets(logResult: false),
            ctx,
            tips,
            quests,
            npcs,
            OpenFullPhone);
    }

    private void OpenFullPhone()
    {
        if (_aiClient is null)
            return;

        Game1.playSound("smallSelect");
        Game1.activeClickableMenu = new PocketPhoneMenu(
            _config,
            _theme,
            () => ReloadAssets(logResult: false),
            SaveConfig,
            CaptureFullSnapshot,
            _aiClient,
            _aiCache);
    }

    private (DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs) CaptureFullSnapshot()
    {
        var dayCtx = _stateReader!.CaptureDayContext();
        var ownedItems = InventoryScanner.ScanAllOwnedItems();
        dayCtx.OwnedItemIds = new HashSet<string>(
            ownedItems.Where(o => !string.IsNullOrWhiteSpace(o.BareItemId) && o.Stack > 0).Select(o => o.BareItemId),
            StringComparer.OrdinalIgnoreCase);
        dayCtx.HayInStorage = ownedItems
            .Where(o => string.Equals(o.BareItemId, "178", StringComparison.OrdinalIgnoreCase) && o.Stack > 0)
            .Sum(o => o.Stack);
        dayCtx.ReadyBundleItems = _stateReader.BuildReadyBundleExtractItems(ownedItems);
        dayCtx.ReadyMuseumItems = _stateReader.BuildReadyMuseumExtractItems(ownedItems);
        var tips = _ruleEngine!.BuildDailyTips(dayCtx);
        var quests = _stateReader.BuildQuestAdvices(_config, dayCtx, ownedItems);
        var npcs = _stateReader.BuildNpcProfiles(_config, ownedItems, dayCtx, quests);
        return (dayCtx, tips, quests, npcs);
    }

    private void SaveConfig()
    {
        this.Helper.WriteConfig(_config);
        ReloadAssets(logResult: false);
    }
}
