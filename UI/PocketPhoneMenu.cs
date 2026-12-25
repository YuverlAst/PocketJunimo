using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using PocketJunimo.AI;
using PocketJunimo.Config;
using PocketJunimo.Core;
using StardewValley;
using StardewValley.Menus;

namespace PocketJunimo.UI;

/// <summary>
/// 极简星露谷原版木纹羊皮纸风「随身祝尼魔」主界面：
/// 4 个扁平直达标签、动态精确布局（零越界）、按 F5 免重启热重载主题，支持手柄 + 键鼠双模。
/// </summary>
public sealed class PocketPhoneMenu : IClickableMenu
{
    private enum PhoneTab
    {
        Today = 0,
        Quests = 1,
        Npcs = 2,
        Advisor = 3
    }

    private readonly ModConfig _config;
    private readonly PhoneTheme _theme;
    private readonly Action _reloadTheme;
    private readonly Action _saveConfig;
    private readonly Func<(DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs)> _refreshProvider;
    private readonly MultiModelAiClient _aiClient;
    private readonly AdvisorSessionCache _aiCache;

    private DayContextSnapshot _dayCtx;
    private IReadOnlyList<ProgressiveTip> _tips;
    private List<QuestAdvice> _quests;
    private List<NpcProfile> _npcs;

    private PhoneTab _activeTab = PhoneTab.Today;
    private readonly Dictionary<string, int> _revealLevels = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _expandedNpcIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _showAllNpcs;

    private int _scrollOffset;
    private int _maxScroll;
    private int _lastContentHeight;
    private int _selectedIndex;
    private int _lastMouseX = -1;
    private int _lastMouseY = -1;
    private bool _closeHovered;
    private bool _homeHovered;
    private string _toastNotice = "";
    private int _toastTicks;
    private readonly InputNavigationGuard _inputGuard = new(navCooldownMs: 175, actionCooldownMs: 170);

    private readonly PhoneLayoutCache _layoutCache = new();
    private List<CachedCardItem> InteractiveCards => _layoutCache.InteractiveCards;
    private int ContentOriginX => _viewportRect.X + 10;
    private int ContentOriginY => _viewportRect.Y + 10 - _scrollOffset;
    private int ComputeContentWidth() => Math.Max(120, _viewportRect.Width - 20 - (_maxScroll > 0 ? (_theme.IsNativeWoodStyle ? 22 : 8) : 0));
    private readonly Rectangle[] _tabRects = new Rectangle[4];
    private Rectangle _closeBtnRect;
    private Rectangle _homeBtnRect;
    private Rectangle _statusBarRect;
    private Rectangle _tabBarRect;
    private Rectangle _viewportRect;
    private Rectangle _nativePanelRect;

    private readonly object _aiLock = new();
    private string _aiTransientNotice = "";
    private string _aiDefaultHint = "选一个你想问的方向，参谋会结合眼下农场情况给几句简短建议。";

    private static readonly string[] TabLabels = { "今日", "任务", "人物", "参谋" };
    private static readonly RasterizerState ScissorRasterizer = new() { ScissorTestEnable = true };

    public PocketPhoneMenu(
        ModConfig config,
        PhoneTheme theme,
        Action reloadTheme,
        Action saveConfig,
        Func<(DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs)> refreshProvider,
        MultiModelAiClient aiClient,
        AdvisorSessionCache aiCache)
    {
        _config = config;
        _theme = theme;
        _reloadTheme = reloadTheme;
        _saveConfig = saveConfig;
        _refreshProvider = refreshProvider;
        _aiClient = aiClient;
        _aiCache = aiCache;

        if (!_config.AiEnabled)
        {
            _aiDefaultHint = "深度参谋已在设置中关闭；今日、任务与人物三页的全部本地功能仍可照常使用。";
        }
        else if (string.IsNullOrWhiteSpace(_config.AiApiKey) &&
                 !string.Equals(_config.AiProvider, "Ollama", StringComparison.OrdinalIgnoreCase))
        {
            _aiDefaultHint = "尚未填写参谋密钥：可在主菜单 Mod 设置中填入，或运行 Mod 目录下的「一键安装与配置」向导；前三个页签全部功能均免费离线可用。";
        }

        var snap = _refreshProvider();
        _dayCtx = snap.ctx;
        _tips = snap.tips;
        _quests = snap.quests;
        _npcs = snap.npcs;
        _aiCache.EnsureDay(_dayCtx);

        RecalculateLayout();
    }

    private void RecalculateLayout(int? desiredContentHeight = null)
    {
        var m = _theme.Metrics;
        int vw = Game1.uiViewport.Width;
        int vh = Game1.uiViewport.Height;

        var font = Game1.smallFont;
        if (_theme.IsNativeWoodStyle)
        {
            float nativeTabScale = Math.Min(m.CaptionScale, 0.70f);
            int nativeTabH = Math.Max(40, (int)Math.Ceiling(TextWrapHelper.MeasureGameFont(font, "今日", nativeTabScale).Height) + 18);
            int nativeChromeH = (nativeTabH - 4) + 20 + 26 + 4 + 18;
            int nativeMaxH = Math.Min(m.PanelMaxHeight, vh - 48);
            int nativeTargetH = desiredContentHeight.HasValue
                ? Math.Clamp(nativeChromeH + desiredContentHeight.Value, Math.Min(330, nativeMaxH), nativeMaxH)
                : nativeMaxH;

            bool isCenterWide = string.Equals(m.PanelDock, "center", StringComparison.OrdinalIgnoreCase);
            int desiredW = isCenterWide ? Math.Max(m.PanelWidth, 680) : m.PanelWidth;
            this.width = Math.Min(desiredW, vw - 48);
            this.height = nativeTargetH;
            int nMarginX = Math.Max(16, m.PanelMarginX);
            this.xPositionOnScreen = isCenterWide
                ? Math.Max(20, (vw - this.width) / 2)
                : (string.Equals(m.PanelDock, "right", StringComparison.OrdinalIgnoreCase)
                    ? Math.Max(20, vw - this.width - nMarginX)
                    : nMarginX);
            this.yPositionOnScreen = Math.Max(24, (vh - this.height) / 2);

            _nativePanelRect = new Rectangle(
                this.xPositionOnScreen,
                this.yPositionOnScreen + nativeTabH - 4,
                this.width,
                this.height - (nativeTabH - 4));

            int tabGap = 4;
            int tabsStartX = _nativePanelRect.X + 14;
            int tabsTotalW = Math.Min(isCenterWide ? 420 : _nativePanelRect.Width - 68, Math.Max(200, _nativePanelRect.Width - 68));
            int eachTabW = (tabsTotalW - tabGap * 3) / 4;
            _tabBarRect = new Rectangle(tabsStartX, this.yPositionOnScreen, tabsTotalW, nativeTabH);
            for (int i = 0; i < 4; i++)
            {
                int w = i == 3 ? (tabsTotalW - eachTabW * 3 - tabGap * 3) : eachTabW;
                _tabRects[i] = new Rectangle(tabsStartX + i * (eachTabW + tabGap), this.yPositionOnScreen, w, nativeTabH);
            }

            _closeBtnRect = new Rectangle(_nativePanelRect.Right - 40, this.yPositionOnScreen + 2, 36, 36);
            // 留足 20px 顶边避开 9-slice 木框顶梁与选中页签底边，彻底杜绝压字
            _statusBarRect = new Rectangle(_nativePanelRect.X + 18, _nativePanelRect.Y + 20, _nativePanelRect.Width - 36, 26);
            _viewportRect = new Rectangle(
                _nativePanelRect.X + 16,
                _statusBarRect.Bottom + 4,
                _nativePanelRect.Width - 32,
                Math.Max(120, _nativePanelRect.Bottom - 18 - (_statusBarRect.Bottom + 4)));
            _homeBtnRect = Rectangle.Empty;
            return;
        }

        int tabH = (int)Math.Ceiling(TextWrapHelper.MeasureGameFont(font, "今日", m.TabScale).Height) + 14;
        // 26(额头) + 32(状态栏) + tabH(底部手机导航栏) + 32(下巴Home键)
        int chromeHeight = 26 + 32 + tabH + 32;

        int maxPanelH = Math.Min(m.PanelMaxHeight, vh - 48);
        int targetH = desiredContentHeight.HasValue
            ? Math.Clamp(chromeHeight + desiredContentHeight.Value, Math.Min(330, maxPanelH), maxPanelH)
            : maxPanelH;

        bool isPhoneCenter = string.Equals(m.PanelDock, "center", StringComparison.OrdinalIgnoreCase);
        this.width = Math.Min(isPhoneCenter ? Math.Max(m.PanelWidth, 620) : m.PanelWidth, vw - 40);
        this.height = targetH;
        int marginX = Math.Max(16, m.PanelMarginX);
        this.xPositionOnScreen = isPhoneCenter
            ? Math.Max(20, (vw - this.width) / 2)
            : (string.Equals(m.PanelDock, "right", StringComparison.OrdinalIgnoreCase)
                ? Math.Max(20, vw - this.width - marginX)
                : marginX);
        this.yPositionOnScreen = Math.Max(24, (vh - this.height) / 2);

        int screenX = this.xPositionOnScreen + 12;
        int screenY = this.yPositionOnScreen + 26;
        int screenW = this.width - 24;
        int screenH = this.height - 58;

        _statusBarRect = new Rectangle(screenX, screenY, screenW, 32);
        _closeBtnRect = new Rectangle(_statusBarRect.Right - 30, _statusBarRect.Y + 2, 28, 28);

        _tabBarRect = new Rectangle(screenX, screenY + screenH - tabH, screenW, tabH);
        int tabW = screenW / 4;
        for (int i = 0; i < 4; i++)
        {
            int w = i == 3 ? (screenW - tabW * 3) : tabW;
            _tabRects[i] = new Rectangle(screenX + i * tabW, _tabBarRect.Y, w, tabH);
        }

        _viewportRect = new Rectangle(screenX, _statusBarRect.Bottom, screenW, Math.Max(120, _tabBarRect.Y - _statusBarRect.Bottom));
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        RecalculateLayout();
        _layoutCache.MarkDirty();
    }

    public override void update(GameTime time)
    {
        base.update(time);
        if (_toastTicks > 0)
            _toastTicks--;

        // 手柄右摇杆平滑滚动长内容（不依赖 gamepadControls 标志，连接手柄即刻可用），并同步视口焦点
        if (_maxScroll > 0)
        {
            var pad = Game1.input.GetGamePadState();
            if (pad.IsConnected && Math.Abs(pad.ThumbSticks.Right.Y) > 0.25f)
                ApplyScrollDelta(-(int)(pad.ThumbSticks.Right.Y * 10f), syncSelectionIfOffscreen: true);
        }
    }

    private void ShowToast(string msg)
    {
        _toastNotice = msg;
        _toastTicks = 120;
    }

    private void SwitchTab(PhoneTab tab)
    {
        if (_activeTab == tab)
            return;
        _activeTab = tab;
        _scrollOffset = 0;
        _selectedIndex = 0;
        _layoutCache.MarkDirty();
        Game1.playSound("smallSelect");
    }

    private void RefreshLiveState()
    {
        var snap = _refreshProvider();
        _dayCtx = snap.ctx;
        _tips = snap.tips;
        _quests = snap.quests;
        _npcs = snap.npcs;
        _layoutCache.MarkDirty();
    }

    private int GetRevealLevel(string id) => _revealLevels.TryGetValue(id, out int lv) ? lv : 1;

    private void CycleRevealLevel(string id, int maxLevel = 3)
    {
        int cur = GetRevealLevel(id);
        _revealLevels[id] = cur >= maxLevel ? 1 : cur + 1;
        _layoutCache.MarkDirty();
        Game1.playSound("shwip");
    }

    public void TriggerGamepadTabStep(int delta)
    {
        SwitchTab((PhoneTab)(((int)_activeTab + delta + 4) % 4));
    }

    public void TriggerGamepadMoveSelection(int delta)
    {
        if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
            MoveSelection(delta);
    }

    public void TriggerGamepadClose()
    {
        Game1.playSound("bigDeSelect");
        this.exitThisMenuNoSound();
    }

    /// <summary>由 SMAPI ButtonPressed 直接转发手柄 A，彻底绕过星露谷对虚拟鼠标坐标的模拟点击。</summary>
    public void TriggerGamepadPrimaryAction()
    {
        if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
            _selectedIndex >= 0 && _selectedIndex < InteractiveCards.Count)
        {
            InteractiveCards[_selectedIndex].PrimaryAction?.Invoke();
        }
    }

    /// <summary>由 SMAPI ButtonPressed 直接转发手柄 X，用于一键追踪任务或关注/取消关注 NPC。</summary>
    public void TriggerGamepadSecondaryAction()
    {
        if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
            _selectedIndex >= 0 && _selectedIndex < InteractiveCards.Count)
        {
            InteractiveCards[_selectedIndex].SecondaryAction?.Invoke();
        }
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (_closeBtnRect.Contains(x, y) || (!_homeBtnRect.IsEmpty && _homeBtnRect.Contains(x, y)))
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            if (_tabRects[i].Contains(x, y))
            {
                SwitchTab((PhoneTab)i);
                return;
            }
        }

        if (_viewportRect.Contains(x, y))
        {
            var (cx, cy) = PhoneLayoutCache.ScreenToContent(x, y, ContentOriginX, ContentOriginY);
            for (int i = 0; i < InteractiveCards.Count; i++)
            {
                var card = InteractiveCards[i];
                if (card.Layout.ActionButtonBounds.HasValue &&
                    PhoneLayoutCache.ContainsPoint(card.Layout.ActionButtonBounds.Value, cx, cy))
                {
                    _selectedIndex = i;
                    if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
                        card.SecondaryAction?.Invoke();
                    return;
                }

                if (PhoneLayoutCache.ContainsPoint(card.Layout.CardBounds, cx, cy))
                {
                    _selectedIndex = i;
                    if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
                        card.PrimaryAction?.Invoke();
                    return;
                }
            }
        }

        if (!this.isWithinBounds(x, y))
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
        }
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        Game1.playSound("bigDeSelect");
        this.exitThisMenuNoSound();
    }

    public override void performHoverAction(int x, int y)
    {
        // 手柄模式下左摇杆会同时驱动星露谷虚拟光标移动；跳过悬停抢焦点，彻底杜绝与摇杆逐项切换打架导致的跳格
        if (Game1.options.gamepadControls)
        {
            _closeHovered = false;
            _homeHovered = false;
            return;
        }

        _closeHovered = _closeBtnRect.Contains(x, y);
        _homeHovered = !_homeBtnRect.IsEmpty && _homeBtnRect.Contains(x, y);

        // 只有鼠标真正移动时才更新悬停焦点
        if (x == _lastMouseX && y == _lastMouseY)
            return;
        _lastMouseX = x;
        _lastMouseY = y;

        if (!_viewportRect.Contains(x, y))
            return;

        var (cx, cy) = PhoneLayoutCache.ScreenToContent(x, y, ContentOriginX, ContentOriginY);
        for (int i = 0; i < InteractiveCards.Count; i++)
        {
            if (PhoneLayoutCache.ContainsPoint(InteractiveCards[i].Layout.CardBounds, cx, cy))
            {
                _selectedIndex = i;
                break;
            }
        }
    }

    public override void applyMovementKey(int direction)
    {
        // 手柄导航由 ModEntry.OnButtonPressed 统一拦截并 Suppress，键盘导航由 receiveKeyPress 处理
    }

    public override void receiveScrollWheelAction(int direction)
    {
        int delta = direction > 0 ? -44 : 44;
        ApplyScrollDelta(delta, syncSelectionIfOffscreen: Game1.options.gamepadControls);
    }

    private void ApplyScrollDelta(int delta, bool syncSelectionIfOffscreen)
    {
        int oldOffset = _scrollOffset;
        _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, _maxScroll);
        int appliedDelta = _scrollOffset - oldOffset;
        if (appliedDelta == 0 || InteractiveCards.Count == 0)
            return;

        // 手柄右摇杆滑离原焦点时，自动将高亮焦点同步到当前视口内的卡片，避免后续动左摇杆或按 A/X 时跳回旧位置
        if (syncSelectionIfOffscreen && !IsCardVisible(_selectedIndex))
        {
            int visibleIdx = FindNearestVisibleCardIndex(preferTop: appliedDelta > 0);
            if (visibleIdx >= 0)
                _selectedIndex = visibleIdx;
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        switch (key)
        {
            case Keys.F5:
                _reloadTheme();
                RefreshLiveState();
                RecalculateLayout();
                _layoutCache.MarkDirty();
                ShowToast("已热重载主题与攻略库");
                Game1.playSound("coin");
                break;
            case Keys.Escape:
                Game1.playSound("bigDeSelect");
                this.exitThisMenuNoSound();
                break;
            case Keys.Q:
            case Keys.Left:
                SwitchTab((PhoneTab)(((int)_activeTab + 3) % 4));
                break;
            case Keys.E:
            case Keys.Right:
                SwitchTab((PhoneTab)(((int)_activeTab + 1) % 4));
                break;
            case Keys.Up:
            case Keys.W:
                if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
                    MoveSelection(-1);
                break;
            case Keys.Down:
            case Keys.S:
                if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
                    MoveSelection(1);
                break;
            case Keys.Enter:
            case Keys.Space:
                if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
                    _selectedIndex >= 0 && _selectedIndex < InteractiveCards.Count)
                    InteractiveCards[_selectedIndex].PrimaryAction?.Invoke();
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        if (InteractiveCards.Count == 0)
            return;

        // 若当前选中项不在可视区域内（如右摇杆/鼠标滚轮大幅滑动后），就近落到当前视口内的可见卡片，不瞬间弹回旧位置
        if (!IsCardVisible(_selectedIndex))
        {
            int visibleIdx = FindNearestVisibleCardIndex(preferTop: delta > 0);
            if (visibleIdx >= 0)
            {
                _selectedIndex = visibleIdx;
                Game1.playSound("shiny4");
                EnsureSelectedCardInView();
                return;
            }
        }

        _selectedIndex = Math.Clamp(_selectedIndex + delta, 0, InteractiveCards.Count - 1);
        Game1.playSound("shiny4");
        EnsureSelectedCardInView();
    }

    private void EnsureSelectedCardInView()
    {
        if (_selectedIndex >= 0 && _selectedIndex < InteractiveCards.Count)
            _scrollOffset = PhoneLayoutCache.ComputeScrollToEnsureVisible(
                InteractiveCards[_selectedIndex].Layout.CardBounds, _scrollOffset, _maxScroll, _viewportRect.Top, _viewportRect.Bottom);
    }

    private bool IsCardVisible(int index)
        => index >= 0 && index < InteractiveCards.Count &&
           PhoneLayoutCache.IsCardVisibleInViewport(InteractiveCards[index].Layout.CardBounds, ContentOriginY, _viewportRect.Top, _viewportRect.Bottom);

    private int FindNearestVisibleCardIndex(bool preferTop)
        => PhoneLayoutCache.FindNearestVisibleInteractiveIndex(InteractiveCards, ContentOriginY, _viewportRect.Top, _viewportRect.Bottom, preferTop);

    private void TriggerAiAdvisor(AiPromptPreset preset, bool forceRefresh = false)
    {
        RefreshLiveState();
        _aiCache.EnsureDay(_dayCtx);

        // 若当天已有该方向缓存且当前正在查看其他方向，先 0 Token 秒切回来看；再点一次或强制刷新才重新请求
        if (!forceRefresh &&
            _aiCache.TryGet(preset, out _) &&
            _aiCache.GetLastViewedPreset() != preset)
        {
            _aiCache.SetLastViewedPreset(preset);
            lock (_aiLock)
                _aiTransientNotice = "";
            Game1.playSound("smallSelect");
            return;
        }

        // 未配置 API Key（或关闭 AI）时，点「今日顺路动线」直接提供零费用本地规则骨架版，真正开箱即用
        bool hasRemoteAi = _config.AiEnabled
            && (!string.IsNullOrWhiteSpace(_config.AiApiKey)
                || string.Equals(_config.AiProvider, "Ollama", StringComparison.OrdinalIgnoreCase));
        if (!hasRemoteAi && preset == AiPromptPreset.TodayRoute)
        {
            var skeleton = DailyStrategyPlanner.Build(_dayCtx, _tips, _quests, _npcs);
            string offlineAdvice = skeleton.BuildOfflineRouteAdvice(_dayCtx) + "\n（当前为免费离线规则版；配好 API Key 后可由 AI 深度润色）";
            if (_aiCache.TryBeginLoading(preset))
                _aiCache.CompleteLoading(preset, true, offlineAdvice, _dayCtx.TimeOfDay, _dayCtx.CurrentLocationName);
            lock (_aiLock)
                _aiTransientNotice = "";
            Game1.playSound("smallSelect");
            return;
        }

        if (!_aiCache.TryBeginLoading(preset))
            return;

        lock (_aiLock)
            _aiTransientNotice = "正在翻看农场近况，稍候片刻…";

        Game1.playSound("smallSelect");

        int reqTime = _dayCtx.TimeOfDay;
        string reqLoc = _dayCtx.CurrentLocationName;
        string userPrompt = PromptContextBuilder.BuildUserPrompt(preset, _dayCtx, _tips, _quests, _npcs);
        var npcsSnapshot = _npcs.ToList();

        _ = Task.Run(async () =>
        {
            var result = await _aiClient.AskAsync(_config, PromptContextBuilder.SystemPrompt, userPrompt).ConfigureAwait(false);
            string finalText = result.Success && preset == AiPromptPreset.TodayRoute
                ? RouteCarryListBuilder.Apply(result.Text, npcsSnapshot)
                : result.Text;
            _aiCache.CompleteLoading(preset, result.Success, finalText, reqTime, reqLoc);
            lock (_aiLock)
                _aiTransientNotice = result.Success ? "" : result.Text;
        });
    }

    public override void draw(SpriteBatch b)
    {
        var font = Game1.smallFont;
        EnsureLayoutUpToDate(font);

        var m = _theme.Metrics;
        var outer = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);
        var tabIcons = new[] { PocketTabIcon.Today, PocketTabIcon.Quests, PocketTabIcon.Npcs, PocketTabIcon.Advisor };
        int[] tabTextX = new int[4];

        if (_theme.IsNativeWoodStyle)
        {
            // 方案 A：星露谷原版背包木框风（先画未选中顶部页签 -> 主木框 -> 当前选中页签，自然前后衔接）
            for (int i = 0; i < 4; i++)
            {
                if ((int)_activeTab != i)
                    TextWrapHelper.DrawNativeWoodTab(b, _tabRects[i], active: false);
            }
            TextWrapHelper.DrawNativeWoodPanel(b, _nativePanelRect, drawShadow: true);
            TextWrapHelper.DrawNativeWoodTab(b, _tabRects[(int)_activeTab], active: true);
            _homeBtnRect = Rectangle.Empty;
            TextWrapHelper.DrawNativeCloseButton(b, _closeBtnRect, _closeHovered);

            float nativeTabScale = Math.Min(m.CaptionScale, 0.70f);
            for (int i = 0; i < 4; i++)
            {
                bool active = (int)_activeTab == i;
                int yShift = active ? 1 : 4;
                var labelSz = TextWrapHelper.MeasureGameFont(font, TabLabels[i], nativeTabScale);
                int iconEstW = i == 1 ? 8 : 16;
                int totalW = iconEstW + 3 + (int)Math.Ceiling(labelSz.Width);
                int startX = _tabRects[i].Center.X - totalW / 2;
                int drawnIconW = TextWrapHelper.DrawTabIcon(b, tabIcons[i], startX, _tabRects[i].Center.Y + yShift, active);
                tabTextX[i] = startX + drawnIconW + 3;
            }
        }
        else
        {
            // 1. 炭灰金属 16-bit 像素手机外壳（听筒 + 镜头 + 天气灯 + 状态栏信号与体力电量 + 侧键 + 底部 Home 键）
            var chassis = TextWrapHelper.DrawPixelPhoneChassis(b, outer, _dayCtx, _theme, _homeHovered);
            _homeBtnRect = chassis.HomeButtonRect;
            TextWrapHelper.DrawStatusCloseIcon(b, _closeBtnRect, _closeHovered);

            // 2. 底部手机导航栏（Bottom Tab Bar）底色 + 4 颗星露谷原生像素图标（PointClamp 锐利绘制）
            b.Draw(Game1.staminaRect, _tabBarRect, _theme.TabBarBg);
            b.Draw(Game1.staminaRect, new Rectangle(_tabBarRect.X, _tabBarRect.Y, _tabBarRect.Width, 1), _theme.TabBorder);

            for (int i = 0; i < 4; i++)
            {
                bool active = (int)_activeTab == i;
                if (active)
                {
                    b.Draw(Game1.staminaRect, _tabRects[i], _theme.TabActiveBg);
                    b.Draw(Game1.staminaRect, new Rectangle(_tabRects[i].X, _tabRects[i].Y, _tabRects[i].Width, 3), GetTabAccentColor((PhoneTab)i));
                }
                if (i > 0)
                    b.Draw(Game1.staminaRect, new Rectangle(_tabRects[i].X, _tabRects[i].Y + 6, 1, _tabRects[i].Height - 12), _theme.TabBorder * 0.6f);

                var labelSz = TextWrapHelper.MeasureGameFont(font, TabLabels[i], m.TabScale);
                int iconEstW = i == 1 ? 8 : 16;
                int totalW = iconEstW + 4 + (int)Math.Ceiling(labelSz.Width);
                int startX = _tabRects[i].Center.X - totalW / 2;
                int drawnIconW = TextWrapHelper.DrawTabIcon(b, tabIcons[i], startX, _tabRects[i].Center.Y + 1, active);
                tabTextX[i] = startX + drawnIconW + 4;
            }
        }

        // 切换平滑采样绘制缩放中文字体
        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

        // 3. 状态栏左侧时间/提示
        string statusText = _toastTicks > 0
            ? _toastNotice
            : $"{AdvisorRuleEngine.FormatSeasonZh(_dayCtx.Season)}{_dayCtx.DayOfMonth}日 {AdvisorRuleEngine.FormatTime(_dayCtx.TimeOfDay)}";
        int maxStatusW = _theme.IsNativeWoodStyle
            ? Math.Max(120, _statusBarRect.Width - 16)
            : Math.Max(100, _statusBarRect.Width - 116);
        float baseStatusScale = _theme.IsNativeWoodStyle ? m.BodyScale : m.CaptionScale;
        var rawStSz = TextWrapHelper.MeasureGameFont(font, statusText, baseStatusScale);
        float stScale = CardLayoutEngine.ComputeFittedTextScale(rawStSz.Width, maxStatusW, baseStatusScale, horizontalPadding: 0);
        var stSz = Math.Abs(stScale - baseStatusScale) < 0.001f
            ? rawStSz
            : TextWrapHelper.MeasureGameFont(font, statusText, stScale);
        Color toastColor = _theme.IsNativeWoodStyle ? _theme.AccentGreen : new Color(118, 224, 146);
        TextWrapHelper.DrawScaledText(
            b,
            font,
            statusText,
            new Vector2(_statusBarRect.X + 6, _statusBarRect.Center.Y - stSz.Height / 2f),
            _toastTicks > 0 ? toastColor : _theme.StatusBarText,
            stScale);
        if (_theme.IsNativeWoodStyle)
        {
            b.Draw(Game1.staminaRect, new Rectangle(_statusBarRect.X + 2, _statusBarRect.Bottom, _statusBarRect.Width - 4, 2), _theme.CardDivider * 0.75f);
        }

        // 4. 页签文字
        float drawnTabScale = _theme.IsNativeWoodStyle ? Math.Min(m.CaptionScale, 0.70f) : m.TabScale;
        for (int i = 0; i < 4; i++)
        {
            bool active = (int)_activeTab == i;
            var sz = TextWrapHelper.MeasureGameFont(font, TabLabels[i], drawnTabScale);
            int yShift = _theme.IsNativeWoodStyle ? (active ? 1 : 4) : 1;
            Color tabColor = _theme.IsNativeWoodStyle
                ? (active ? _theme.TextTitle : _theme.TextMuted)
                : (active ? GetTabAccentColor((PhoneTab)i) : _theme.TextMuted);
            TextWrapHelper.DrawScaledText(
                b,
                font,
                TabLabels[i],
                new Vector2(tabTextX[i], _tabRects[i].Center.Y - sz.Height / 2f + yShift),
                tabColor,
                drawnTabScale);
        }

        // 5. 清爽滚动内容区（直接使用已缓存的内容坐标布局，并对视口外卡片做剔除）
        DrawActiveTabContentWithScissor(b, font);

        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        // 6. 滚动条（原生木框用星露谷原版等比例木质滑块，手机风用极细柔和滚动条）
        if (_maxScroll > 0)
        {
            float ratio = _scrollOffset / (float)_maxScroll;
            if (_theme.IsNativeWoodStyle)
            {
                int trackH = _viewportRect.Height - 20;
                TextWrapHelper.DrawNativeWoodenScrollbar(b, _viewportRect.Right - 20, _viewportRect.Y + 10, trackH, ratio);
            }
            else
            {
                int trackH = _viewportRect.Height - 16;
                int thumbH = Math.Max(28, trackH * _viewportRect.Height / Math.Max(1, _layoutCache.TotalHeight));
                int thumbY = _viewportRect.Y + 8 + (int)((trackH - thumbH) * ratio);
                b.Draw(Game1.staminaRect, new Rectangle(_viewportRect.Right - 8, _viewportRect.Y + 8, 5, trackH), _theme.CardDivider * 0.65f);
                b.Draw(Game1.staminaRect, new Rectangle(_viewportRect.Right - 8, thumbY, 5, thumbH), _theme.TextMuted * 0.8f);
            }
        }

        if (!Game1.options.hardwareCursor)
            this.drawMouse(b);
    }

    private string? BuildAdvisorSignature()
    {
        if (_activeTab != PhoneTab.Advisor)
            return null;

        _aiCache.EnsureDay(_dayCtx);
        var (isLoading, loadingPreset) = _aiCache.GetLoadingState();
        var activeAdvice = _aiCache.GetLastViewed();
        var activePreset = _aiCache.GetLastViewedPreset();
        string notice;
        lock (_aiLock)
            notice = _aiTransientNotice;

        return $"{isLoading}|{(int?)loadingPreset}|{(int?)activePreset}|{activeAdvice?.GeneratedTimeOfDay}|{activeAdvice?.Text.Length}|{notice}";
    }

    private void EnsureLayoutUpToDate(SpriteFont font)
    {
        bool gamepad = Game1.options.gamepadControls;
        string? advisorSig = BuildAdvisorSignature();
        int contentW = ComputeContentWidth();
        if (!_layoutCache.NeedsRebuild(contentW, gamepad, advisorSig))
            return;

        RebuildActiveTabCache(font, contentW, gamepad, advisorSig);

        // 先按最新内容高度定好外框，杜绝绘制中途改高度导致的单帧抖动
        int totalHeight = _layoutCache.TotalHeight;
        if (Math.Abs(totalHeight - _lastContentHeight) > 6)
        {
            _lastContentHeight = totalHeight;
            RecalculateLayout(totalHeight);
        }

        _maxScroll = Math.Max(0, totalHeight - (_viewportRect.Height - 10));
        _scrollOffset = Math.Clamp(_scrollOffset, 0, _maxScroll);

        // 若滚动条显隐或外框变化改变了内容可用宽度，按最终宽度精准重排一次
        int finalContentW = ComputeContentWidth();
        if (finalContentW != contentW)
        {
            RebuildActiveTabCache(font, finalContentW, gamepad, advisorSig);
            totalHeight = _layoutCache.TotalHeight;
            _maxScroll = Math.Max(0, totalHeight - (_viewportRect.Height - 10));
            _scrollOffset = Math.Clamp(_scrollOffset, 0, _maxScroll);
        }

        _selectedIndex = InteractiveCards.Count > 0
            ? Math.Clamp(_selectedIndex, 0, InteractiveCards.Count - 1)
            : 0;
    }

    private void RebuildActiveTabCache(SpriteFont font, int contentW, bool gamepadMode, string? advisorSig)
    {
        var cards = new List<CachedCardItem>();
        CachedSummaryBanner? summaryBanner = null;
        CachedEmptyNotice? emptyNotice = null;

        int endY = _activeTab switch
        {
            PhoneTab.Today => BuildTodayTabCache(font, contentW, cards, out summaryBanner),
            PhoneTab.Quests => BuildQuestsTabCache(font, contentW, gamepadMode, cards, out emptyNotice),
            PhoneTab.Npcs => BuildNpcsTabCache(font, contentW, gamepadMode, cards),
            PhoneTab.Advisor => BuildAdvisorTabCache(font, contentW, cards),
            _ => 0
        };

        _layoutCache.Commit(contentW, gamepadMode, advisorSig, endY + 12, summaryBanner, emptyNotice, cards);
    }

    private void DrawActiveTabContentWithScissor(SpriteBatch b, SpriteFont font)
    {
        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        var innerClip = new Rectangle(_viewportRect.X, _viewportRect.Y + 2, _viewportRect.Width - 6, _viewportRect.Height - 4);
        var clipRect = Rectangle.Intersect(innerClip, b.GraphicsDevice.Viewport.Bounds);
        if (clipRect.Width <= 0 || clipRect.Height <= 0)
            return;

        b.End();
        b.GraphicsDevice.ScissorRectangle = clipRect;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ScissorRasterizer);

        int originX = ContentOriginX;
        int originY = ContentOriginY;

        if (_layoutCache.SummaryBanner is { } banner &&
            PhoneLayoutCache.IsRangeVisible(banner.Bounds.Y, banner.Bounds.Bottom, originY, _viewportRect.Top, _viewportRect.Bottom))
        {
            RenderSummaryBanner(b, font, banner, originX, originY);
        }

        if (_layoutCache.EmptyNotice is { } empty)
        {
            int cur = originY + empty.StartY;
            foreach (string line in empty.Lines)
            {
                TextWrapHelper.DrawScaledText(b, font, line, new Vector2(originX + 6, cur), _theme.TextMuted, empty.Scale);
                cur += empty.LineHeight;
            }
        }

        int interactiveIdx = 0;
        foreach (var card in _layoutCache.AllCards)
        {
            bool selected = card.IsInteractive && interactiveIdx == _selectedIndex;
            if (card.IsInteractive)
                interactiveIdx++;

            var bounds = card.Layout.CardBounds;
            if (!PhoneLayoutCache.IsRangeVisible(bounds.Y, bounds.Bottom, originY, _viewportRect.Top, _viewportRect.Bottom))
                continue;

            RenderCard(b, font, card, originX, originY, selected);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
    }

    private void RenderSummaryBanner(SpriteBatch b, SpriteFont font, CachedSummaryBanner banner, int originX, int originY)
    {
        var sumRect = OffsetRect(banner.Bounds, originX, originY);
        if (!_theme.IsNativeWoodStyle)
            TextWrapHelper.DrawSoftCard(b, sumRect, _theme.TabBarBg, _theme.CardDivider, 1);

        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, ScissorRasterizer);
        if (_theme.IsNativeWoodStyle)
            TextWrapHelper.DrawNativeSlotCard(b, sumRect, _theme.CardBg, _theme.CardBorder, selected: false);
        int drawnWeatherW = TextWrapHelper.DrawWeatherIcon(b, sumRect.X + banner.PadX, sumRect.Center.Y, _dayCtx);
        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ScissorRasterizer);

        int sumY = sumRect.Y + banner.PadY;
        int sumTextX = sumRect.X + banner.PadX + drawnWeatherW + 8;
        foreach (string line in banner.Lines)
        {
            TextWrapHelper.DrawScaledText(b, font, line, new Vector2(sumTextX, sumY), _theme.TextTitle, banner.Scale);
            sumY += banner.LineHeight;
        }
    }

    private static Rectangle OffsetRect(LayoutRect r, int originX, int originY)
        => new(originX + r.X, originY + r.Y, r.Width, r.Height);

    private Color GetTabAccentColor(PhoneTab tab) => tab switch
    {
        PhoneTab.Today => _theme.AccentGreen,
        PhoneTab.Quests => _theme.AccentGold,
        PhoneTab.Npcs => _theme.AccentAlert,
        PhoneTab.Advisor => _theme.AccentPurple,
        _ => _theme.TextTitle
    };

    private Color ResolveRoleColor(string role, bool isAlertTitle = false, Color? titleAccent = null) => role switch
    {
        "title" => isAlertTitle ? _theme.AccentAlert : (titleAccent ?? _theme.TextTitle),
        "blue" => _theme.AccentBlue,
        "green" => _theme.AccentGreen,
        "alert" => _theme.AccentAlert,
        "gold" => _theme.AccentGold,
        "purple" => _theme.AccentPurple,
        "muted" => _theme.TextMuted,
        _ => _theme.TextPrimary
    };

    private void RenderCard(
        SpriteBatch b,
        SpriteFont font,
        CachedCardItem card,
        int originX,
        int originY,
        bool selected)
    {
        var layout = card.Layout;
        bool isAlert = card.IsAlert;
        var rect = OffsetRect(layout.CardBounds, originX, originY);
        Color accent = isAlert
            ? _theme.AccentAlert
            : (!string.IsNullOrEmpty(card.CardAccentColorRole) ? ResolveRoleColor(card.CardAccentColorRole) : _theme.TextTitle);
        Color bg = selected ? _theme.CardSelectedBg : _theme.CardBg;
        Color border = selected ? _theme.SelectedBorder : (isAlert ? _theme.AccentAlert * 0.75f : _theme.CardBorder);
        if (_theme.IsNativeWoodStyle)
        {
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, ScissorRasterizer);
            TextWrapHelper.DrawNativeSlotCard(b, rect, bg, border, selected);
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ScissorRasterizer);
        }
        else
        {
            TextWrapHelper.DrawSoftCard(b, rect, bg, border, selected ? 2 : 1);

            // 手机风格左侧 3px 语义色标条，原生木框风去掉色条以保持原版羊皮纸纯粹感
            int stripeInset = selected ? 2 : 1;
            b.Draw(
                Game1.staminaRect,
                new Rectangle(rect.X + stripeInset, rect.Y + stripeInset, 3, Math.Max(4, rect.Height - stripeInset * 2)),
                accent * (selected ? 1.0f : 0.85f));
        }

        Color titleColor = _theme.IsNativeWoodStyle
            ? (isAlert ? _theme.AccentAlert : _theme.TextTitle)
            : ResolveRoleColor("title", isAlert, accent);
        TextWrapHelper.DrawLaidOutBlock(b, font, layout.TitleBlock, titleColor, originX, originY);

        bool needsPointSprites = (layout.HeartRowBounds.HasValue && layout.FriendshipHearts.HasValue)
            || (layout.PortraitBounds.HasValue && !string.IsNullOrWhiteSpace(layout.PortraitNpcInternalName))
            || layout.ItemSlots.Count > 0;
        if (needsPointSprites)
        {
            // 用 PointClamp 一次切换批量绘制原版像素头像框、物品图标槽与小红心，锐利不糊
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, ScissorRasterizer);

            if (layout.PortraitBounds.HasValue && !string.IsNullOrWhiteSpace(layout.PortraitNpcInternalName))
                TextWrapHelper.DrawNpcPortrait(b, OffsetRect(layout.PortraitBounds.Value, originX, originY), layout.PortraitNpcInternalName);

            if (layout.HeartRowBounds.HasValue && layout.FriendshipHearts.HasValue)
                TextWrapHelper.DrawFriendshipHearts(b, OffsetRect(layout.HeartRowBounds.Value, originX, originY), layout.FriendshipHearts.Value);

            foreach (var slot in layout.ItemSlots)
                TextWrapHelper.DrawInventoryItemSlot(b, OffsetRect(slot.Bounds, originX, originY), slot.ItemId, slot.Quality);

            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ScissorRasterizer);
        }

        if (layout.ActionButtonBounds.HasValue && !string.IsNullOrWhiteSpace(card.ActionButtonLabel))
        {
            var btnRect = OffsetRect(layout.ActionButtonBounds.Value, originX, originY);
            Color activeBtnColor = !string.IsNullOrEmpty(card.ActiveButtonColorRole)
                ? ResolveRoleColor(card.ActiveButtonColorRole)
                : _theme.AccentGreen;
            Color btnFill = card.ActionButtonActive ? activeBtnColor : _theme.TabBarBg;
            Color btnBorder = card.ActionButtonActive ? btnFill : _theme.TabBorder;
            TextWrapHelper.DrawSoftCard(b, btnRect, btnFill, btnBorder, 1);

            var sz = TextWrapHelper.MeasureGameFont(font, card.ActionButtonLabel, _theme.Metrics.CaptionScale);
            TextWrapHelper.DrawScaledText(
                b,
                font,
                card.ActionButtonLabel,
                new Vector2(btnRect.Center.X - sz.Width / 2f, btnRect.Center.Y - sz.Height / 2f),
                card.ActionButtonActive ? Color.White : _theme.TextPrimary,
                _theme.Metrics.CaptionScale);
        }

        foreach (var body in layout.BodyBlocks)
            TextWrapHelper.DrawLaidOutBlock(b, font, body, ResolveRoleColor(body.ColorRole), originX, originY);

        if (layout.FooterBlock is not null)
            TextWrapHelper.DrawLaidOutBlock(b, font, layout.FooterBlock, _theme.TextMuted, originX, originY);
    }

    private int BuildTodayTabCache(SpriteFont font, int w, List<CachedCardItem> cards, out CachedSummaryBanner? summaryBanner)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);
        int y = 0;

        // 顶部一行清爽概览条（带星露谷原版像素天气图标；宽屏居中手账额外展示体力、背包空位与今日特摊）
        var summaryParts = new List<string>
        {
            $"天气：{AdvisorRuleEngine.FormatWeatherZh(_dayCtx)}",
            $"运势：{AdvisorRuleEngine.FormatLuckLabel(_dayCtx.DailyLuck)}"
        };
        if (w >= 520)
        {
            summaryParts.Add($"体力 {_dayCtx.Stamina}/{_dayCtx.MaxStamina}");
            summaryParts.Add($"背包空位 {_dayCtx.FreeInventorySlots}");
        }
        if (_dayCtx.IsTravelingCartToday)
            summaryParts.Add("猪车营业");
        if (_dayCtx.IsBooksellerToday)
            summaryParts.Add("书商来访");
        summaryParts.Add($"剩{_dayCtx.DaysLeftInSeason}天");
        string summary = string.Join(" | ", summaryParts);
        summaryBanner = PhoneLayoutCache.BuildSummaryBanner(summary, w, m.BodyScale, m.CardPaddingX, 10, 30, Measure);
        y += summaryBanner.Bounds.Height + m.CardGap;

        foreach (var tip in _tips)
        {
            int level = GetRevealLevel($"tip:{tip.Id}");

            var blocks = new List<TextBlockSpec>
            {
                new() { Text = tip.Level1, Scale = m.BodyScale, ColorRole = "primary" }
            };
            if (level >= 2 && !string.IsNullOrWhiteSpace(tip.Level2))
                blocks.Add(new TextBlockSpec { Text = $"详情 · {tip.Level2}", Scale = m.BodyScale, ColorRole = "blue" });
            if (level >= 3 && !string.IsNullOrWhiteSpace(tip.Level3))
                blocks.Add(new TextBlockSpec { Text = $"策略 · {tip.Level3}", Scale = m.BodyScale, ColorRole = "green" });

            var spec = new CardSpec
            {
                HeaderTag = tip.Tag,
                Title = $"{tip.Title} ({level}/3)",
                BodyBlocks = blocks
            };

            var layout = CardLayoutEngine.LayoutCard(spec, 0, y, w, m, Measure);
            string tipAccentRole = tip.IsSpecialAlert
                ? "alert"
                : (tip.Tag.Contains("倾向") ? "blue" : "green");

            string tipId = tip.Id;
            cards.Add(new CachedCardItem
            {
                Id = tipId,
                Layout = layout,
                IsAlert = tip.IsSpecialAlert,
                CardAccentColorRole = tipAccentRole,
                PrimaryAction = () => CycleRevealLevel($"tip:{tipId}", 3)
            });

            y += layout.CardBounds.Height + m.CardGap;
        }

        return y;
    }

    private int BuildQuestsTabCache(SpriteFont font, int w, bool gamepadMode, List<CachedCardItem> cards, out CachedEmptyNotice? emptyNotice)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);
        emptyNotice = null;
        int y = 0;

        // 社区中心仓库可交材料卡片（按「房间 · 收集包」分组；开启远程提取后可按单个收集包精准提取）
        if (_dayCtx.ReadyBundleItems.Count > 0)
        {
            var readyItems = _dayCtx.ReadyBundleItems;
            var bundleGroups = BundleExtractPlanner.GroupByBundle(readyItems);
            int bundleLevel = Math.Min(GetRevealLevel("cc:ready-bundles"), 2);
            var bundleBlocks = new List<TextBlockSpec>();

            if (bundleLevel >= 2)
            {
                foreach (var grp in bundleGroups)
                {
                    string itemsText = string.Join("、", grp.Items.Select(bi =>
                    {
                        string qTag = RemoteGiftExtractor.FormatQualitySuffix(bi.MinQuality);
                        return $"{bi.DisplayName}{qTag}x{bi.StillNeedCount}({bi.SourceLabel})";
                    }));
                    string roomPrefix = string.IsNullOrWhiteSpace(grp.AreaName) ? "" : $"{grp.AreaName}·";
                    bundleBlocks.Add(new TextBlockSpec
                    {
                        Text = $"{roomPrefix}{grp.BundleName}：{itemsText}",
                        Scale = m.BodyScale,
                        ColorRole = "green"
                    });
                }
            }
            else
            {
                string preview = string.Join("、", bundleGroups.Take(3).Select(grp =>
                {
                    string roomPrefix = string.IsNullOrWhiteSpace(grp.AreaName) ? "" : $"{grp.AreaName}·";
                    return $"{roomPrefix}{grp.BundleName}({grp.Items.Count}项)";
                }));
                if (bundleGroups.Count > 3)
                    preview += $" 等{bundleGroups.Count}包";

                bundleBlocks.Add(new TextBlockSpec
                {
                    Text = preview,
                    Scale = m.BodyScale,
                    ColorRole = "green"
                });

                if (_config.EnableRemoteGiftExtract && bundleGroups.Count > 1)
                {
                    bundleBlocks.Add(new TextBlockSpec
                    {
                        Text = "点开可按单个收集包分别提取，免得一次拿太多找不到。",
                        Scale = m.CaptionScale,
                        ColorRole = "muted"
                    });
                }
            }

            int maxIcons = w >= 520 ? 12 : 8;
            var bundleSpec = new CardSpec
            {
                Title = $"社区中心可交材料 ({bundleGroups.Count}包·{readyItems.Count}项) ({bundleLevel}/2)",
                ItemIcons = readyItems.Take(maxIcons).Select(bi => new ItemIconSpec(bi.ItemId, bi.MinQuality, bi.StillNeedCount)).ToList(),
                BodyBlocks = bundleBlocks
            };
            var bundleLayout = CardLayoutEngine.LayoutCard(bundleSpec, 0, y, w, m, Measure);
            cards.Add(new CachedCardItem
            {
                Id = "cc-ready-bundles",
                Layout = bundleLayout,
                CardAccentColorRole = "green",
                PrimaryAction = () => CycleRevealLevel("cc:ready-bundles", 2)
            });

            bool showExtractBars = _config.EnableRemoteGiftExtract && (bundleLevel >= 2 || bundleGroups.Count == 1);
            y += bundleLayout.CardBounds.Height + (showExtractBars ? 4 : m.CardGap);

            if (showExtractBars)
            {
                string prefix = gamepadMode ? "[A] " : "> ";
                foreach (var grp in bundleGroups)
                {
                    string roomPrefix = string.IsNullOrWhiteSpace(grp.AreaName) ? "" : $"{grp.AreaName}·";
                    string itemNames = string.Join("、", grp.Items.Take(3).Select(bi => bi.DisplayName));
                    if (grp.Items.Count > 3)
                        itemNames += "…";

                    var grpExtractSpec = new CardSpec
                    {
                        Title = $"{prefix}提取「{roomPrefix}{grp.BundleName}」({grp.Items.Count}项：{itemNames})"
                    };
                    var grpExtractLayout = CardLayoutEngine.LayoutCard(grpExtractSpec, 0, y, w, m, Measure);

                    var capturedGroupItems = grp.Items.ToList();
                    string capturedBundleName = grp.BundleName;
                    cards.Add(new CachedCardItem
                    {
                        Id = $"cc-extract:{grp.AreaName}:{grp.BundleName}",
                        Layout = grpExtractLayout,
                        CardAccentColorRole = "green",
                        PrimaryAction = () =>
                        {
                            RemoteGiftExtractor.TryExtractBundleItems(capturedGroupItems, (ok, msg) =>
                            {
                                Game1.playSound(ok ? "coin" : "cancel");
                                ShowToast(ok ? $"{capturedBundleName}：{msg}" : msg);
                                if (ok)
                                    RefreshLiveState();
                            });
                        }
                    });
                    y += grpExtractLayout.CardBounds.Height + 4;
                }

                if (bundleGroups.Count > 1)
                {
                    var allExtractSpec = new CardSpec
                    {
                        Title = $"{prefix}全部一次提取 ({readyItems.Count}项)"
                    };
                    var allExtractLayout = CardLayoutEngine.LayoutCard(allExtractSpec, 0, y, w, m, Measure);

                    var capturedAll = readyItems.ToList();
                    cards.Add(new CachedCardItem
                    {
                        Id = "cc-extract-all",
                        Layout = allExtractLayout,
                        CardAccentColorRole = "blue",
                        PrimaryAction = () =>
                        {
                            RemoteGiftExtractor.TryExtractBundleItems(capturedAll, (ok, msg) =>
                            {
                                Game1.playSound(ok ? "coin" : "cancel");
                                ShowToast(msg);
                                if (ok)
                                    RefreshLiveState();
                            });
                        }
                    });
                    y += allExtractLayout.CardBounds.Height + m.CardGap;
                }
                else
                {
                    y += Math.Max(0, m.CardGap - 4);
                }
            }
        }

        // 博物馆仓库未捐藏品卡片（开启远程提取后可一键提取到背包直接去捐）
        if (_dayCtx.ReadyMuseumItems.Count > 0)
        {
            var museumItems = _dayCtx.ReadyMuseumItems;
            int museumLevel = Math.Min(GetRevealLevel("museum:ready-donations"), 2);
            var museumBlocks = new List<TextBlockSpec>();

            if (museumLevel >= 2)
            {
                string detailList = string.Join("、", museumItems.Select(mi => $"{mi.DisplayName}({mi.SourceLabel})"));
                museumBlocks.Add(new TextBlockSpec
                {
                    Text = detailList,
                    Scale = m.BodyScale,
                    ColorRole = "blue"
                });
            }
            else
            {
                string preview = string.Join("、", museumItems.Take(4).Select(mi => mi.DisplayName));
                if (museumItems.Count > 4)
                    preview += $" 等{museumItems.Count}项";

                museumBlocks.Add(new TextBlockSpec
                {
                    Text = preview,
                    Scale = m.BodyScale,
                    ColorRole = "blue"
                });
            }

            int maxMuseumIcons = w >= 520 ? 12 : 8;
            var museumSpec = new CardSpec
            {
                Title = $"博物馆可捐藏品 ({museumItems.Count}项) ({museumLevel}/2)",
                ItemIcons = museumItems.Take(maxMuseumIcons).Select(mi => new ItemIconSpec(mi.ItemId, 0, 1)).ToList(),
                BodyBlocks = museumBlocks
            };
            var museumLayout = CardLayoutEngine.LayoutCard(museumSpec, 0, y, w, m, Measure);
            cards.Add(new CachedCardItem
            {
                Id = "museum-ready-donations",
                Layout = museumLayout,
                CardAccentColorRole = "blue",
                PrimaryAction = () => CycleRevealLevel("museum:ready-donations", 2)
            });
            y += museumLayout.CardBounds.Height + (_config.EnableRemoteGiftExtract ? 4 : m.CardGap);

            if (_config.EnableRemoteGiftExtract)
            {
                string prefix = gamepadMode ? "[A] " : "> ";
                var extractSpec = new CardSpec
                {
                    Title = $"{prefix}一键提取全部可捐藏品 ({museumItems.Count}项)"
                };
                var extractLayout = CardLayoutEngine.LayoutCard(extractSpec, 0, y, w, m, Measure);

                var capturedMuseum = museumItems.ToList();
                cards.Add(new CachedCardItem
                {
                    Id = "museum-extract-all",
                    Layout = extractLayout,
                    CardAccentColorRole = "blue",
                    PrimaryAction = () =>
                    {
                        RemoteGiftExtractor.TryExtractBundleItems(capturedMuseum, (ok, msg) =>
                        {
                            Game1.playSound(ok ? "coin" : "cancel");
                            ShowToast(msg);
                            if (ok)
                                RefreshLiveState();
                        }, itemCategoryLabel: "博物馆藏品");
                    }
                });
                y += extractLayout.CardBounds.Height + m.CardGap;
            }
        }

        if (_quests.Count == 0 && _dayCtx.ReadyBundleItems.Count == 0 && _dayCtx.ReadyMuseumItems.Count == 0)
        {
            emptyNotice = PhoneLayoutCache.BuildEmptyNotice(
                "当前任务日志中没有进行中的任务。接到信件或公告板委托后会自动显示在这里。",
                y + 8, w, m.BodyScale, m.LineSpacing, Measure);
            return emptyNotice.StartY + emptyNotice.Lines.Count * emptyNotice.LineHeight + 20;
        }

        foreach (var q in _quests)
        {
            int maxLv = q.MaxRevealLevel;
            int level = Math.Min(GetRevealLevel($"quest:{q.Key}"), maxLv);
            var blocks = new List<TextBlockSpec>();

            if (!string.IsNullOrWhiteSpace(q.TargetItemName))
            {
                string chestSummary = q.ChestHits.Count > 0
                    ? string.Join("，", q.ChestHits.Take(3).Select(h => $"{h.LocationLabel}x{h.Count}"))
                    : "仓库无";
                string stockText = $"目标：{q.TargetItemName}x{q.RequiredCount} | 背包 {q.BackpackCount} | {chestSummary}";
                blocks.Add(new TextBlockSpec
                {
                    Text = stockText,
                    Scale = m.BodyScale,
                    ColorRole = q.TotalOwned >= q.RequiredCount ? "green" : "gold"
                });

                if (q.NeededForBundle)
                    blocks.Add(new TextBlockSpec { Text = "提醒：社区中心献祭仍缺此物品，建议优先留样。", Scale = m.BodyScale, ColorRole = "alert" });
            }

            if (!string.IsNullOrWhiteSpace(q.TargetNpcDisplayName))
            {
                string npcText = level >= 2 && !string.IsNullOrWhiteSpace(q.NpcScheduleLevel2)
                    ? $"{q.TargetNpcDisplayName} 日程：{q.NpcScheduleLevel2}"
                    : $"{q.TargetNpcDisplayName}：{q.NpcAreaLevel1}";
                blocks.Add(new TextBlockSpec { Text = npcText, Scale = m.BodyScale, ColorRole = "blue" });
            }

            if (!string.IsNullOrWhiteSpace(q.HintLevel1))
                blocks.Add(new TextBlockSpec { Text = $"线索 · {q.HintLevel1}", Scale = m.BodyScale, ColorRole = "primary" });
            if (level >= 2 && !string.IsNullOrWhiteSpace(q.HintLevel2))
                blocks.Add(new TextBlockSpec { Text = $"获取 · {q.HintLevel2}", Scale = m.BodyScale, ColorRole = "blue" });
            if (level >= 3 && !string.IsNullOrWhiteSpace(q.HintLevel3))
                blocks.Add(new TextBlockSpec { Text = $"策略 · {q.HintLevel3}", Scale = m.BodyScale, ColorRole = "green" });

            string pinLabel = gamepadMode
                ? (q.IsPinned ? "[X]追踪中" : "[X]追踪")
                : (q.IsPinned ? "追踪中" : "追踪");
            string titleWithProgress = maxLv > 1 ? $"{q.Title} ({level}/{maxLv})" : q.Title;
            var spec = new CardSpec
            {
                Title = titleWithProgress,
                ActionButtonLabel = pinLabel,
                ItemIcons = !string.IsNullOrWhiteSpace(q.TargetItemId)
                    ? new List<ItemIconSpec> { new(q.TargetItemId) }
                    : null,
                BodyBlocks = blocks
            };

            var layout = CardLayoutEngine.LayoutCard(spec, 0, y, w, m, Measure);
            string questAccentRole = q.NeededForBundle ? "alert" : (q.IsPinned ? "gold" : "blue");

            string questKey = q.Key;
            bool wasPinned = q.IsPinned;
            int capturedMaxLv = maxLv;
            cards.Add(new CachedCardItem
            {
                Id = questKey,
                Layout = layout,
                IsAlert = q.NeededForBundle,
                ActionButtonLabel = pinLabel,
                ActionButtonActive = q.IsPinned,
                ActiveButtonColorRole = "gold",
                CardAccentColorRole = questAccentRole,
                PrimaryAction = () =>
                {
                    if (capturedMaxLv > 1)
                        CycleRevealLevel($"quest:{questKey}", capturedMaxLv);
                },
                SecondaryAction = () =>
                {
                    _config.SetActivePinnedQuestKey(wasPinned ? "" : questKey);
                    _saveConfig();
                    RefreshLiveState();
                    Game1.playSound("coin");
                }
            });

            y += layout.CardBounds.Height + m.CardGap;
        }

        return y;
    }

    private int BuildNpcsTabCache(SpriteFont font, int w, bool gamepadMode, List<CachedCardItem> cards)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);
        int y = 0;

        int trackedCount = _npcs.Count(n => n.IsTracked);
        var visibleNpcs = _showAllNpcs
            ? _npcs
            : _npcs.Where(n => n.IsTracked || n.IsBirthdayToday).Take(12).ToList();

        if (!_showAllNpcs && visibleNpcs.Count == 0)
            visibleNpcs = _npcs.Take(6).ToList();

        // 顶部切换全部/关注条（精简单行不换行）
        var toggleSpec = new CardSpec
        {
            Title = _showAllNpcs
                ? $"全部村民 ({_npcs.Count}) · 只看关注"
                : $"已关注 {trackedCount} 人 · 展开全部村民"
        };
        var toggleLayout = CardLayoutEngine.LayoutCard(toggleSpec, 0, y, w, m, Measure);
        cards.Add(new CachedCardItem
        {
            Id = "npc-toggle-all",
            Layout = toggleLayout,
            CardAccentColorRole = "blue",
            PrimaryAction = () =>
            {
                _showAllNpcs = !_showAllNpcs;
                _scrollOffset = 0;
                _layoutCache.MarkDirty();
                Game1.playSound("smallSelect");
            }
        });
        y += toggleLayout.CardBounds.Height + m.CardGap;

        foreach (var npc in visibleNpcs)
        {
            bool expanded = _expandedNpcIds.Contains(npc.InternalName);
            var blocks = new List<TextBlockSpec>();

            // 今日聊天状态 + 本周送礼次数（2/2）+ 临近生日提醒
            string socialStatus = AdvisorRuleEngine.FormatNpcSocialStatus(npc);
            string socialRole = npc.IsBirthdayToday
                ? "alert"
                : (npc.TalkedToToday && !npc.CanGiftToday ? "muted" : "gold");
            blocks.Add(new TextBlockSpec
            {
                Text = socialStatus,
                Scale = m.BodyScale,
                ColorRole = socialRole
            });

            blocks.Add(new TextBlockSpec
            {
                Text = expanded ? $"今日日程：{npc.ScheduleDetailLevel2}" : npc.ScheduleSummaryLevel1,
                Scale = m.BodyScale,
                ColorRole = "primary"
            });

            if (!npc.CanMeetNow && !string.IsNullOrWhiteSpace(npc.AccessBlockReason))
            {
                string meetPart = string.IsNullOrWhiteSpace(npc.EarliestMeetHint) ? "" : $"（{npc.EarliestMeetHint}）";
                blocks.Add(new TextBlockSpec
                {
                    Text = $"当前不可进：{npc.AccessBlockReason}{meetPart}",
                    Scale = m.BodyScale,
                    ColorRole = "alert"
                });
            }

            string bpText = npc.BackpackGifts.Count > 0
                ? "背包可送：" + string.Join("、", npc.BackpackGifts.Take(4).Select(FormatGiftMatch))
                : "背包可送：无";
            blocks.Add(new TextBlockSpec
            {
                Text = bpText,
                Scale = m.BodyScale,
                ColorRole = npc.BackpackGifts.Count > 0 ? "green" : "muted"
            });

            string stText = npc.StorageGifts.Count > 0
                ? "仓库可送：" + string.Join("；", npc.StorageGifts.Take(3).Select(g => $"{FormatGiftMatch(g)}({g.SourceLabel})"))
                : "仓库可送：无";
            blocks.Add(new TextBlockSpec
            {
                Text = stText,
                Scale = m.BodyScale,
                ColorRole = npc.StorageGifts.Count > 0 ? "blue" : "muted"
            });

            if (expanded)
            {
                if (npc.UnownedLovedGifts.Count > 0)
                    blocks.Add(new TextBlockSpec { Text = "暂无但最爱：" + string.Join("、", npc.UnownedLovedGifts), Scale = m.BodyScale, ColorRole = "alert" });
                if (npc.UnownedLikedGifts.Count > 0)
                    blocks.Add(new TextBlockSpec { Text = "暂无但喜欢：" + string.Join("、", npc.UnownedLikedGifts), Scale = m.BodyScale, ColorRole = "muted" });
            }

            string trackLabel = gamepadMode
                ? (npc.IsTracked ? "[X]已关注" : "[X]+关注")
                : (npc.IsTracked ? "已关注" : "+关注");
            var giftIcons = npc.BackpackGifts
                .Concat(npc.StorageGifts)
                .Where(g => !string.IsNullOrWhiteSpace(g.ItemId))
                .GroupBy(g => g.ItemId, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Take(6)
                .Select(g => new ItemIconSpec(g.ItemId, g.Quality, g.Count))
                .ToList();

            var spec = new CardSpec
            {
                HeaderTag = npc.IsBirthdayToday ? "生日" : "",
                Title = npc.DisplayName,
                PortraitNpcInternalName = npc.InternalName,
                FriendshipHearts = npc.FriendshipHearts,
                ItemIcons = giftIcons.Count > 0 ? giftIcons : null,
                ActionButtonLabel = trackLabel,
                BodyBlocks = blocks
            };

            var layout = CardLayoutEngine.LayoutCard(spec, 0, y, w, m, Measure);
            string npcAccentRole = npc.IsBirthdayToday ? "alert" : (npc.IsTracked ? "green" : "title");

            string internalName = npc.InternalName;
            cards.Add(new CachedCardItem
            {
                Id = internalName,
                Layout = layout,
                IsAlert = npc.IsBirthdayToday,
                ActionButtonLabel = trackLabel,
                ActionButtonActive = npc.IsTracked,
                ActiveButtonColorRole = "green",
                CardAccentColorRole = npcAccentRole,
                PrimaryAction = () =>
                {
                    if (!_expandedNpcIds.Add(internalName))
                        _expandedNpcIds.Remove(internalName);
                    _layoutCache.MarkDirty();
                    Game1.playSound("shwip");
                },
                SecondaryAction = () =>
                {
                    _config.ToggleTrackedNpc(internalName);
                    _saveConfig();
                    RefreshLiveState();
                    Game1.playSound("coin");
                }
            });

            y += layout.CardBounds.Height + m.CardGap;

            // 可选全图一键提取推荐礼（默认关闭，仅当在设置中手动开启且展开 NPC 卡片时显示）
            if (_config.EnableRemoteGiftExtract && expanded && npc.StorageGifts.Count > 0)
            {
                var bestExtract = RemoteGiftExtractor.SelectBestExtractableGift(npc.StorageGifts, out _);
                if (bestExtract is not null)
                {
                    string qTag = RemoteGiftExtractor.FormatQualitySuffix(bestExtract.Quality);
                    string actionHint = gamepadMode ? "[A] " : "> ";
                    string titleText = bestExtract.IsCautioned
                        ? $"{actionHint}取出慎送礼：{bestExtract.DisplayName}{qTag} ({bestExtract.CautionReason}·{bestExtract.SourceLabel})"
                        : $"{actionHint}取出推荐礼：{bestExtract.DisplayName}{qTag} ({bestExtract.SourceLabel})";
                    var extractSpec = new CardSpec { Title = titleText };
                    var extractLayout = CardLayoutEngine.LayoutCard(extractSpec, 0, y, w, m, Measure);

                    var capturedGift = bestExtract;
                    cards.Add(new CachedCardItem
                    {
                        Id = $"extract:{internalName}",
                        Layout = extractLayout,
                        CardAccentColorRole = bestExtract.IsCautioned ? "gold" : "green",
                        PrimaryAction = () =>
                        {
                            RemoteGiftExtractor.TryExtractOneToInventory(capturedGift, (ok, msg) =>
                            {
                                Game1.playSound(ok ? "coin" : "cancel");
                                ShowToast(msg);
                                if (ok)
                                    RefreshLiveState();
                            });
                        }
                    });
                    y += extractLayout.CardBounds.Height + m.CardGap;
                }
            }
        }

        return y;
    }

    private int BuildAdvisorTabCache(SpriteFont font, int w, List<CachedCardItem> cards)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);
        int y = 0;

        _aiCache.EnsureDay(_dayCtx);
        var (isLoading, loadingPreset) = _aiCache.GetLoadingState();
        var activeAdvice = _aiCache.GetLastViewed();
        var activePreset = _aiCache.GetLastViewedPreset();

        string transientNotice;
        lock (_aiLock)
            transientNotice = _aiTransientNotice;

        var presets = new (AiPromptPreset preset, string title)[]
        {
            (AiPromptPreset.TodayRoute, "今日顺路动线"),
            (AiPromptPreset.PriorityAndBundle, "近期防错过"),
            (AiPromptPreset.DecisionTradeoff, "资源与任务取舍")
        };

        foreach (var (preset, title) in presets)
        {
            bool hasCache = _aiCache.TryGet(preset, out var cachedItem);
            bool isCurrent = activePreset == preset && hasCache;
            string btnTitle;
            if (isLoading && loadingPreset == preset)
                btnTitle = $"思索中 · {title}";
            else if (isCurrent)
                btnTitle = $"> {title}（再点按当前时间重算）";
            else if (hasCache && cachedItem is not null)
                btnTitle = $"> {title}（{AdvisorRuleEngine.FormatTime(cachedItem.GeneratedTimeOfDay)}已生成）";
            else
                btnTitle = $"> {title}";

            var spec = new CardSpec
            {
                Title = btnTitle,
                ActionButtonLabel = isCurrent ? "查看中" : ""
            };

            var layout = CardLayoutEngine.LayoutCard(spec, 0, y, w, m, Measure);

            var capturedPreset = preset;
            cards.Add(new CachedCardItem
            {
                Id = $"ai:{capturedPreset}",
                Layout = layout,
                ActionButtonLabel = isCurrent ? "查看中" : null,
                ActionButtonActive = isCurrent,
                ActiveButtonColorRole = "purple",
                CardAccentColorRole = isCurrent ? "purple" : "title",
                PrimaryAction = () => TriggerAiAdvisor(capturedPreset, forceRefresh: false),
                SecondaryAction = () => TriggerAiAdvisor(capturedPreset, forceRefresh: true)
            });

            y += layout.CardBounds.Height + 6;
        }

        // 回复展示卡：常驻展示当日上次生成的建议，按行语义分色便于快速扫读
        string replyTitle = "参谋建议";
        string replyBody;
        if (!string.IsNullOrWhiteSpace(transientNotice))
        {
            replyBody = transientNotice;
        }
        else if (activeAdvice is not null)
        {
            string presetLabel = activeAdvice.Preset switch
            {
                AiPromptPreset.TodayRoute => "顺路动线",
                AiPromptPreset.PriorityAndBundle => "近期防错过",
                AiPromptPreset.DecisionTradeoff => "资源取舍",
                _ => "参谋建议"
            };
            replyTitle = $"{presetLabel} · {AdvisorRuleEngine.FormatTime(activeAdvice.GeneratedTimeOfDay)}生成";
            replyBody = activeAdvice.Text;
        }
        else
        {
            replyBody = _aiDefaultHint;
        }

        var replyBlocks = PhoneLayoutCache.BuildSemanticAdvisorBlocks(replyBody, m.BodyScale);
        var replySpec = new CardSpec
        {
            Title = replyTitle,
            BodyBlocks = replyBlocks
        };
        var replyLayout = CardLayoutEngine.LayoutCard(replySpec, 0, y, w, m, Measure);
        cards.Add(new CachedCardItem
        {
            Id = "ai-reply",
            Layout = replyLayout,
            IsInteractive = false,
            CardAccentColorRole = "purple"
        });

        return y + replyLayout.CardBounds.Height + 8;
    }

    private static string FormatGiftMatch(GiftMatchItem item) => (item.IsLoved, item.IsCautioned) switch
    {
        (true, true) => $"{item.DisplayName}(最爱·{item.CautionReason})",
        (true, false) => $"{item.DisplayName}(最爱)",
        (false, true) => $"{item.DisplayName}({item.CautionReason})",
        _ => item.DisplayName
    };
}
