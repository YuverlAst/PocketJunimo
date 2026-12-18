using PelicanPocket.AI;
using PelicanPocket.Config;
using PelicanPocket.Core;
using PelicanPocket.Knowledge;
using PelicanPocket.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace PelicanPocket;

/// <summary>
/// PelicanPocket（《鹈鹕镇掌中宝》）SMAPI 入口。
/// </summary>
public sealed class ModEntry : Mod
{
    private ModConfig _config = new();
    private GuideRepository? _guide;
    private AdvisorRuleEngine? _ruleEngine;
    private GameStateReader? _stateReader;
    private MultiModelAiClient? _aiClient;
    private readonly CornerPhoneBadge _cornerBadge = new();

    private bool _hasSpecialAlertToday;
    private bool _pendingMorningPopup;
    private int _morningDelayTicks;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        _aiClient = new MultiModelAiClient();

        string guidePath = Path.Combine(helper.DirectoryPath, "assets", "guide-1.6.zh.json");
        try
        {
            _guide = GuideRepository.LoadFromFile(guidePath);
            this.Monitor.Log($"已加载 1.6 攻略库（版本 {_guide.Version}，收录物品 {_guide.AllItems.Count} 项）。", LogLevel.Info);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"加载攻略库失败，将回退到空白规则库：{ex.Message}", LogLevel.Warn);
            _guide = new GuideRepository(new GuideDatabase());
        }

        _ruleEngine = new AdvisorRuleEngine(_guide);
        _stateReader = new GameStateReader(_guide);

        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.Input.ButtonsChanged += OnButtonsChanged;
        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.Display.RenderedHud += OnRenderedHud;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _aiClient?.Dispose();
        base.Dispose(disposing);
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

        var (ctx, tips, _, npcs) = CaptureFullSnapshot();
        var tracked = npcs.Where(n => n.IsTracked || n.IsBirthdayToday).ToList();
        _hasSpecialAlertToday = _ruleEngine.HasSpecialAlert(tips, tracked);

        var mode = _config.GetMorningPopupModeEnum();
        bool shouldPopup = mode == MorningPopupMode.Always
            || (mode == MorningPopupMode.SpecialDaysOnly && _hasSpecialAlertToday);

        if (shouldPopup)
        {
            // 略延迟半秒等待起床过场/对话完全结束后再淡入，避免和起床事件打架
            _pendingMorningPopup = true;
            _morningDelayTicks = 25;
        }
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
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

        // 若有起床剧情/信件/菜单正在进行，安静等到玩家回到自由操控再弹出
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
        if (!Context.IsWorldReady || !_config.ShowCornerBadge)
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

        _cornerBadge.Draw(e.SpriteBatch, _hasSpecialAlertToday);
    }

    private void OpenMorningBriefing()
    {
        var (ctx, tips, _, npcs) = CaptureFullSnapshot();
        Game1.activeClickableMenu = new MorningBriefingMenu(ctx, tips, npcs, OpenFullPhone);
    }

    private void OpenFullPhone()
    {
        if (_aiClient is null)
            return;

        Game1.playSound("smallSelect");
        Game1.activeClickableMenu = new PocketPhoneMenu(
            _config,
            SaveConfig,
            CaptureFullSnapshot,
            _aiClient);
    }

    private (DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs) CaptureFullSnapshot()
    {
        var dayCtx = _stateReader!.CaptureDayContext();
        var ownedItems = InventoryScanner.ScanAllOwnedItems();
        var tips = _ruleEngine!.BuildDailyTips(dayCtx);
        var quests = _stateReader.BuildQuestAdvices(_config, dayCtx, ownedItems);
        var npcs = _stateReader.BuildNpcProfiles(_config, ownedItems);
        return (dayCtx, tips, quests, npcs);
    }

    private void SaveConfig()
    {
        this.Helper.WriteConfig(_config);
    }
}
