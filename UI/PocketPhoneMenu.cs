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

    private sealed class InteractiveCard
    {
        public string Id { get; init; } = "";
        public Rectangle Bounds { get; set; }
        public Rectangle SecondaryBounds { get; set; }
        public Action? PrimaryAction { get; init; }
        public Action? SecondaryAction { get; init; }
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

    private readonly List<InteractiveCard> _cards = new();
    private readonly Rectangle[] _tabRects = new Rectangle[4];
    private Rectangle _closeBtnRect;
    private Rectangle _homeBtnRect;
    private Rectangle _statusBarRect;
    private Rectangle _tabBarRect;
    private Rectangle _viewportRect;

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
        int tabH = (int)Math.Ceiling(TextWrapHelper.MeasureGameFont(font, "今日", m.TabScale).Height) + 14;
        // 26(额头) + 32(状态栏) + tabH(底部手机导航栏) + 32(下巴Home键)
        int chromeHeight = 26 + 32 + tabH + 32;

        int maxPanelH = Math.Min(m.PanelMaxHeight, vh - 48);
        int targetH = desiredContentHeight.HasValue
            ? Math.Clamp(chromeHeight + desiredContentHeight.Value, Math.Min(330, maxPanelH), maxPanelH)
            : maxPanelH;

        this.width = Math.Min(m.PanelWidth, vw - 40);
        this.height = targetH;
        int marginX = Math.Max(16, m.PanelMarginX);
        this.xPositionOnScreen = string.Equals(m.PanelDock, "right", StringComparison.OrdinalIgnoreCase)
            ? Math.Max(20, vw - this.width - marginX)
            : marginX;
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
        Game1.playSound("smallSelect");
    }

    private void RefreshLiveState()
    {
        var snap = _refreshProvider();
        _dayCtx = snap.ctx;
        _tips = snap.tips;
        _quests = snap.quests;
        _npcs = snap.npcs;
    }

    private int GetRevealLevel(string id) => _revealLevels.TryGetValue(id, out int lv) ? lv : 1;

    private void CycleRevealLevel(string id, int maxLevel = 3)
    {
        int cur = GetRevealLevel(id);
        _revealLevels[id] = cur >= maxLevel ? 1 : cur + 1;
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
            _selectedIndex >= 0 && _selectedIndex < _cards.Count)
        {
            _cards[_selectedIndex].PrimaryAction?.Invoke();
        }
    }

    /// <summary>由 SMAPI ButtonPressed 直接转发手柄 X，用于一键追踪任务或关注/取消关注 NPC。</summary>
    public void TriggerGamepadSecondaryAction()
    {
        if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
            _selectedIndex >= 0 && _selectedIndex < _cards.Count)
        {
            _cards[_selectedIndex].SecondaryAction?.Invoke();
        }
    }

    private static bool IsGamepadButtonPressed(Buttons button)
    {
        if (!Game1.options.gamepadControls)
            return false;
        var pad = Game1.input.GetGamePadState();
        return pad.IsConnected && pad.IsButtonDown(button);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        // 星露谷在手柄模式下会把 A 键转成 receiveLeftClick(当前虚拟光标坐标)：
        // 只要本次触发来自手柄 A，就直接展开/触发当前焦点卡片，绝不受残留虚拟光标位置干扰，也绝不会误关面板！
        if (IsGamepadButtonPressed(Buttons.A))
        {
            if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
                _selectedIndex >= 0 && _selectedIndex < _cards.Count)
            {
                _cards[_selectedIndex].PrimaryAction?.Invoke();
            }
            return;
        }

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
            for (int i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                if (!card.SecondaryBounds.IsEmpty && card.SecondaryBounds.Contains(x, y))
                {
                    _selectedIndex = i;
                    if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
                        card.SecondaryAction?.Invoke();
                    return;
                }

                if (card.Bounds.Contains(x, y))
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
        // 星露谷在手柄模式下会把 X 键转成 receiveRightClick：按 X 应触发当前卡片的次操作（追踪任务 / 关注 NPC）
        if (IsGamepadButtonPressed(Buttons.X))
        {
            if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
                _selectedIndex >= 0 && _selectedIndex < _cards.Count)
            {
                _cards[_selectedIndex].SecondaryAction?.Invoke();
            }
            return;
        }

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

        for (int i = 0; i < _cards.Count; i++)
        {
            if (_cards[i].Bounds.Contains(x, y))
            {
                _selectedIndex = i;
                break;
            }
        }
    }

    public override void applyMovementKey(int direction)
    {
        // 交由 receiveGamePadButton / receiveKeyPress 经 InputNavigationGuard 统一处理，防止重复触发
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
        if (appliedDelta == 0 || _cards.Count == 0)
            return;

        // 手柄右摇杆滑离原焦点时，自动将高亮焦点同步到当前视口内的卡片，避免后续动左摇杆或按 A/X 时跳回旧位置
        if (syncSelectionIfOffscreen && !IsCardVisible(_selectedIndex, appliedDelta))
        {
            int visibleIdx = FindNearestVisibleCardIndex(preferTop: appliedDelta > 0, appliedDelta);
            if (visibleIdx >= 0)
                _selectedIndex = visibleIdx;
        }
    }

    public override void receiveGamePadButton(Buttons b)
    {
        switch (b)
        {
            case Buttons.LeftShoulder:
                SwitchTab((PhoneTab)(((int)_activeTab + 3) % 4));
                break;
            case Buttons.RightShoulder:
                SwitchTab((PhoneTab)(((int)_activeTab + 1) % 4));
                break;
            case Buttons.DPadUp:
            case Buttons.LeftThumbstickUp:
                if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
                    MoveSelection(-1);
                break;
            case Buttons.DPadDown:
            case Buttons.LeftThumbstickDown:
                if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
                    MoveSelection(1);
                break;
            case Buttons.A:
                if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
                    _selectedIndex >= 0 && _selectedIndex < _cards.Count)
                    _cards[_selectedIndex].PrimaryAction?.Invoke();
                break;
            case Buttons.X:
                if (_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64) &&
                    _selectedIndex >= 0 && _selectedIndex < _cards.Count)
                    _cards[_selectedIndex].SecondaryAction?.Invoke();
                break;
            case Buttons.B:
            case Buttons.Start:
            case Buttons.Back:
                Game1.playSound("bigDeSelect");
                this.exitThisMenuNoSound();
                break;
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
                    _selectedIndex >= 0 && _selectedIndex < _cards.Count)
                    _cards[_selectedIndex].PrimaryAction?.Invoke();
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        if (_cards.Count == 0)
            return;

        // 若当前选中项不在可视区域内（如右摇杆/鼠标滚轮大幅滑动后），就近落到当前视口内的可见卡片，不瞬间弹回旧位置
        if (!IsCardVisible(_selectedIndex, 0))
        {
            int visibleIdx = FindNearestVisibleCardIndex(preferTop: delta > 0, 0);
            if (visibleIdx >= 0)
            {
                _selectedIndex = visibleIdx;
                Game1.playSound("shiny4");
                EnsureSelectedCardInView();
                return;
            }
        }

        _selectedIndex = Math.Clamp(_selectedIndex + delta, 0, _cards.Count - 1);
        Game1.playSound("shiny4");
        EnsureSelectedCardInView();
    }

    private void EnsureSelectedCardInView()
    {
        if (_selectedIndex < 0 || _selectedIndex >= _cards.Count)
            return;

        var selectedBounds = _cards[_selectedIndex].Bounds;
        if (selectedBounds.Top < _viewportRect.Top)
            _scrollOffset = Math.Max(0, _scrollOffset - (_viewportRect.Top - selectedBounds.Top + 12));
        else if (selectedBounds.Bottom > _viewportRect.Bottom)
            _scrollOffset = Math.Min(_maxScroll, _scrollOffset + (selectedBounds.Bottom - _viewportRect.Bottom + 12));
    }

    private bool IsCardVisible(int index, int scrollDelta)
    {
        if (index < 0 || index >= _cards.Count)
            return false;

        var b = _cards[index].Bounds;
        int top = b.Top - scrollDelta;
        int bottom = b.Bottom - scrollDelta;
        return bottom > _viewportRect.Top + 8 && top < _viewportRect.Bottom - 8;
    }

    private int FindNearestVisibleCardIndex(bool preferTop, int scrollDelta)
    {
        if (_cards.Count == 0)
            return -1;

        int fallback = -1;
        if (preferTop)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                var b = _cards[i].Bounds;
                int top = b.Top - scrollDelta;
                int bottom = b.Bottom - scrollDelta;
                if (bottom <= _viewportRect.Top + 8 || top >= _viewportRect.Bottom - 8)
                    continue;
                if (top >= _viewportRect.Top - 8)
                    return i;
                if (fallback < 0)
                    fallback = i;
            }
        }
        else
        {
            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                var b = _cards[i].Bounds;
                int top = b.Top - scrollDelta;
                int bottom = b.Bottom - scrollDelta;
                if (bottom <= _viewportRect.Top + 8 || top >= _viewportRect.Bottom - 8)
                    continue;
                if (bottom <= _viewportRect.Bottom + 8)
                    return i;
                if (fallback < 0)
                    fallback = i;
            }
        }

        return fallback;
    }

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
        var m = _theme.Metrics;
        var outer = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);

        // 1. 炭灰金属 16-bit 像素手机外壳（听筒 + 镜头 + 天气灯 + 状态栏信号与体力电量 + 侧键 + 底部 Home 键）
        var chassis = TextWrapHelper.DrawPixelPhoneChassis(b, outer, _dayCtx, _theme, _homeHovered);
        _homeBtnRect = chassis.HomeButtonRect;
        TextWrapHelper.DrawStatusCloseIcon(b, _closeBtnRect, _closeHovered);

        // 2. 底部手机导航栏（Bottom Tab Bar）底色 + 4 颗星露谷原生像素图标（PointClamp 锐利绘制）
        b.Draw(Game1.staminaRect, _tabBarRect, _theme.TabBarBg);
        b.Draw(Game1.staminaRect, new Rectangle(_tabBarRect.X, _tabBarRect.Y, _tabBarRect.Width, 1), _theme.TabBorder);

        var tabIcons = new[] { PocketTabIcon.Today, PocketTabIcon.Quests, PocketTabIcon.Npcs, PocketTabIcon.Advisor };
        int[] tabTextX = new int[4];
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

        // 切换平滑采样绘制缩放中文字体
        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

        // 3. 手机状态栏左侧时间/提示（自动限宽收缩，绝不压到右侧信号与电量图标）
        string statusText = _toastTicks > 0
            ? _toastNotice
            : $"{AdvisorRuleEngine.FormatSeasonZh(_dayCtx.Season)}{_dayCtx.DayOfMonth}日 {AdvisorRuleEngine.FormatTime(_dayCtx.TimeOfDay)}";
        int maxStatusW = Math.Max(100, _statusBarRect.Width - 116);
        var rawStSz = TextWrapHelper.MeasureGameFont(font, statusText, m.CaptionScale);
        float stScale = CardLayoutEngine.ComputeFittedTextScale(rawStSz.Width, maxStatusW, m.CaptionScale, horizontalPadding: 0);
        var stSz = Math.Abs(stScale - m.CaptionScale) < 0.001f
            ? rawStSz
            : TextWrapHelper.MeasureGameFont(font, statusText, stScale);
        TextWrapHelper.DrawScaledText(
            b,
            font,
            statusText,
            new Vector2(_statusBarRect.X + 8, _statusBarRect.Center.Y - stSz.Height / 2f),
            _toastTicks > 0 ? new Color(118, 224, 146) : _theme.StatusBarText,
            stScale);

        // 4. 底部手机导航栏文字
        for (int i = 0; i < 4; i++)
        {
            bool active = (int)_activeTab == i;
            var sz = TextWrapHelper.MeasureGameFont(font, TabLabels[i], m.TabScale);
            TextWrapHelper.DrawScaledText(
                b,
                font,
                TabLabels[i],
                new Vector2(tabTextX[i], _tabRects[i].Center.Y - sz.Height / 2f + 1),
                active ? GetTabAccentColor((PhoneTab)i) : _theme.TextMuted,
                m.TabScale);
        }

        // 5. 清爽滚动内容区
        _cards.Clear();
        int totalHeight = DrawActiveTabContentWithScissor(b, font);
        if (Math.Abs(totalHeight - _lastContentHeight) > 6)
        {
            _lastContentHeight = totalHeight;
            RecalculateLayout(totalHeight);
        }
        _maxScroll = Math.Max(0, totalHeight - (_viewportRect.Height - 10));
        _scrollOffset = Math.Clamp(_scrollOffset, 0, _maxScroll);
        if (_cards.Count > 0)
            _selectedIndex = Math.Clamp(_selectedIndex, 0, _cards.Count - 1);

        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        // 6. 极细现代像素滚动条
        if (_maxScroll > 0)
        {
            int trackH = _viewportRect.Height - 12;
            int thumbH = Math.Max(24, trackH * _viewportRect.Height / Math.Max(1, totalHeight));
            int thumbY = _viewportRect.Y + 6 + (int)((trackH - thumbH) * (_scrollOffset / (float)_maxScroll));
            b.Draw(Game1.staminaRect, new Rectangle(_viewportRect.Right - 6, _viewportRect.Y + 6, 4, trackH), _theme.CardDivider * 0.7f);
            b.Draw(Game1.staminaRect, new Rectangle(_viewportRect.Right - 6, thumbY, 4, thumbH), _theme.TextMuted * 0.7f);
        }

        if (!Game1.options.hardwareCursor)
            this.drawMouse(b);
    }

    private int DrawActiveTabContentWithScissor(SpriteBatch b, SpriteFont font)
    {
        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        var innerClip = new Rectangle(_viewportRect.X, _viewportRect.Y + 2, _viewportRect.Width - 6, _viewportRect.Height - 4);
        var clipRect = Rectangle.Intersect(innerClip, b.GraphicsDevice.Viewport.Bounds);
        if (clipRect.Width <= 0 || clipRect.Height <= 0)
            return 0;

        b.End();
        b.GraphicsDevice.ScissorRectangle = clipRect;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ScissorRasterizer);

        int startX = _viewportRect.X + 6;
        int contentW = _viewportRect.Width - 18;
        int curY = _viewportRect.Y + 10 - _scrollOffset;
        int originY = curY;

        curY = _activeTab switch
        {
            PhoneTab.Today => DrawTodayTab(b, font, startX, curY, contentW),
            PhoneTab.Quests => DrawQuestsTab(b, font, startX, curY, contentW),
            PhoneTab.Npcs => DrawNpcsTab(b, font, startX, curY, contentW),
            PhoneTab.Advisor => DrawAdvisorTab(b, font, startX, curY, contentW),
            _ => curY
        };

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

        return curY - originY + 12;
    }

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
        CardLayoutResult layout,
        bool selected,
        bool isAlert,
        string? actionBtnLabel,
        bool actionBtnActive,
        Color? activeBtnColor = null,
        Color? cardAccentColor = null)
    {
        var rect = TextWrapHelper.ToXnaRect(layout.CardBounds);
        Color accent = isAlert ? _theme.AccentAlert : (cardAccentColor ?? _theme.TextTitle);
        Color bg = selected ? _theme.CardSelectedBg : _theme.CardBg;
        Color border = selected ? _theme.SelectedBorder : (isAlert ? _theme.AccentAlert * 0.75f : _theme.CardBorder);
        TextWrapHelper.DrawSoftCard(b, rect, bg, border, selected ? 2 : 1);

        // 左侧 3px 语义色标条，一眼区分卡片类型、打破纯白黑字单调感
        int stripeInset = selected ? 2 : 1;
        b.Draw(
            Game1.staminaRect,
            new Rectangle(rect.X + stripeInset, rect.Y + stripeInset, 3, Math.Max(4, rect.Height - stripeInset * 2)),
            accent * (selected ? 1.0f : 0.85f));

        TextWrapHelper.DrawLaidOutBlock(b, font, layout.TitleBlock, ResolveRoleColor("title", isAlert, accent));

        if (layout.HeartRowBounds.HasValue && layout.FriendshipHearts.HasValue)
        {
            // 用 PointClamp 保持星露谷原版像素小红心锐利清晰
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, ScissorRasterizer);
            TextWrapHelper.DrawFriendshipHearts(b, TextWrapHelper.ToXnaRect(layout.HeartRowBounds.Value), layout.FriendshipHearts.Value);
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ScissorRasterizer);
        }

        if (layout.ActionButtonBounds.HasValue && !string.IsNullOrWhiteSpace(actionBtnLabel))
        {
            var btnRect = TextWrapHelper.ToXnaRect(layout.ActionButtonBounds.Value);
            Color btnFill = actionBtnActive ? (activeBtnColor ?? _theme.AccentGreen) : _theme.TabBarBg;
            Color btnBorder = actionBtnActive ? btnFill : _theme.TabBorder;
            TextWrapHelper.DrawSoftCard(b, btnRect, btnFill, btnBorder, 1);

            var sz = TextWrapHelper.MeasureGameFont(font, actionBtnLabel, _theme.Metrics.CaptionScale);
            TextWrapHelper.DrawScaledText(
                b,
                font,
                actionBtnLabel,
                new Vector2(btnRect.Center.X - sz.Width / 2f, btnRect.Center.Y - sz.Height / 2f),
                actionBtnActive ? Color.White : _theme.TextPrimary,
                _theme.Metrics.CaptionScale);
        }

        foreach (var body in layout.BodyBlocks)
            TextWrapHelper.DrawLaidOutBlock(b, font, body, ResolveRoleColor(body.ColorRole));

        if (layout.FooterBlock is not null)
            TextWrapHelper.DrawLaidOutBlock(b, font, layout.FooterBlock, _theme.TextMuted);
    }

    private int DrawTodayTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);

        // 顶部一行清爽概览条（浅底徽条 + 湖蓝标题色，不发灰不发黑）
        string summary = $"天气：{AdvisorRuleEngine.FormatWeatherZh(_dayCtx)} | 运势：{AdvisorRuleEngine.FormatLuckLabel(_dayCtx.DailyLuck)} | 剩{_dayCtx.DaysLeftInSeason}天";
        var sumLines = CardLayoutEngine.WrapText(summary, m.BodyScale, w - 16, Measure);
        int sumLineH = CardLayoutEngine.ComputeLineHeight(m.BodyScale, 4, Measure);
        int sumBoxH = sumLines.Count * sumLineH + 10;
        TextWrapHelper.DrawSoftCard(b, new Rectangle(x, y, w, sumBoxH), _theme.TabBarBg, _theme.CardDivider, 1);
        int sumY = y + 5;
        foreach (string line in sumLines)
        {
            TextWrapHelper.DrawScaledText(b, font, line, new Vector2(x + 8, sumY), _theme.TextTitle, m.BodyScale);
            sumY += sumLineH;
        }
        y += sumBoxH + 8;

        foreach (var tip in _tips)
        {
            int level = GetRevealLevel($"tip:{tip.Id}");
            bool selected = _cards.Count == _selectedIndex;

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

            var layout = CardLayoutEngine.LayoutCard(spec, x, y, w, m, Measure);
            Color tipAccent = tip.IsSpecialAlert
                ? _theme.AccentAlert
                : (tip.Tag.Contains("倾向") ? _theme.AccentBlue : _theme.AccentGreen);
            RenderCard(b, font, layout, selected, tip.IsSpecialAlert, null, false, null, tipAccent);

            string tipId = tip.Id;
            _cards.Add(new InteractiveCard
            {
                Id = tipId,
                Bounds = TextWrapHelper.ToXnaRect(layout.CardBounds),
                PrimaryAction = () => CycleRevealLevel($"tip:{tipId}", 3)
            });

            y += layout.CardBounds.Height + m.CardGap;
        }

        return y;
    }

    private int DrawQuestsTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);

        // 社区中心仓库可交材料卡片（按「房间 · 收集包」分组；开启远程提取后可按单个收集包精准提取）
        if (_dayCtx.ReadyBundleItems.Count > 0)
        {
            var readyItems = _dayCtx.ReadyBundleItems;
            var bundleGroups = BundleExtractPlanner.GroupByBundle(readyItems);
            int bundleLevel = Math.Min(GetRevealLevel("cc:ready-bundles"), 2);
            bool bundleSelected = _cards.Count == _selectedIndex;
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

            var bundleSpec = new CardSpec
            {
                Title = $"社区中心可交材料 ({bundleGroups.Count}包·{readyItems.Count}项) ({bundleLevel}/2)",
                BodyBlocks = bundleBlocks
            };
            var bundleLayout = CardLayoutEngine.LayoutCard(bundleSpec, x, y, w, m, Measure);
            RenderCard(b, font, bundleLayout, bundleSelected, false, null, false, null, _theme.AccentGreen);
            _cards.Add(new InteractiveCard
            {
                Id = "cc-ready-bundles",
                Bounds = TextWrapHelper.ToXnaRect(bundleLayout.CardBounds),
                PrimaryAction = () => CycleRevealLevel("cc:ready-bundles", 2)
            });

            bool showExtractBars = _config.EnableRemoteGiftExtract && (bundleLevel >= 2 || bundleGroups.Count == 1);
            y += bundleLayout.CardBounds.Height + (showExtractBars ? 4 : m.CardGap);

            if (showExtractBars)
            {
                string prefix = Game1.options.gamepadControls ? "[A] " : "> ";
                foreach (var grp in bundleGroups)
                {
                    bool grpSelected = _cards.Count == _selectedIndex;
                    string roomPrefix = string.IsNullOrWhiteSpace(grp.AreaName) ? "" : $"{grp.AreaName}·";
                    string itemNames = string.Join("、", grp.Items.Take(3).Select(bi => bi.DisplayName));
                    if (grp.Items.Count > 3)
                        itemNames += "…";

                    var grpExtractSpec = new CardSpec
                    {
                        Title = $"{prefix}提取「{roomPrefix}{grp.BundleName}」({grp.Items.Count}项：{itemNames})"
                    };
                    var grpExtractLayout = CardLayoutEngine.LayoutCard(grpExtractSpec, x, y, w, m, Measure);
                    RenderCard(b, font, grpExtractLayout, grpSelected, false, null, false, null, _theme.AccentGreen);

                    var capturedGroupItems = grp.Items.ToList();
                    string capturedBundleName = grp.BundleName;
                    _cards.Add(new InteractiveCard
                    {
                        Id = $"cc-extract:{grp.AreaName}:{grp.BundleName}",
                        Bounds = TextWrapHelper.ToXnaRect(grpExtractLayout.CardBounds),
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
                    bool allSelected = _cards.Count == _selectedIndex;
                    var allExtractSpec = new CardSpec
                    {
                        Title = $"{prefix}全部一次提取 ({readyItems.Count}项)"
                    };
                    var allExtractLayout = CardLayoutEngine.LayoutCard(allExtractSpec, x, y, w, m, Measure);
                    RenderCard(b, font, allExtractLayout, allSelected, false, null, false, null, _theme.AccentBlue);

                    var capturedAll = readyItems.ToList();
                    _cards.Add(new InteractiveCard
                    {
                        Id = "cc-extract-all",
                        Bounds = TextWrapHelper.ToXnaRect(allExtractLayout.CardBounds),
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
            bool museumSelected = _cards.Count == _selectedIndex;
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

            var museumSpec = new CardSpec
            {
                Title = $"博物馆可捐藏品 ({museumItems.Count}项) ({museumLevel}/2)",
                BodyBlocks = museumBlocks
            };
            var museumLayout = CardLayoutEngine.LayoutCard(museumSpec, x, y, w, m, Measure);
            RenderCard(b, font, museumLayout, museumSelected, false, null, false, null, _theme.AccentBlue);
            _cards.Add(new InteractiveCard
            {
                Id = "museum-ready-donations",
                Bounds = TextWrapHelper.ToXnaRect(museumLayout.CardBounds),
                PrimaryAction = () => CycleRevealLevel("museum:ready-donations", 2)
            });
            y += museumLayout.CardBounds.Height + (_config.EnableRemoteGiftExtract ? 4 : m.CardGap);

            if (_config.EnableRemoteGiftExtract)
            {
                bool extractSelected = _cards.Count == _selectedIndex;
                string prefix = Game1.options.gamepadControls ? "[A] " : "> ";
                var extractSpec = new CardSpec
                {
                    Title = $"{prefix}一键提取全部可捐藏品 ({museumItems.Count}项)"
                };
                var extractLayout = CardLayoutEngine.LayoutCard(extractSpec, x, y, w, m, Measure);
                RenderCard(b, font, extractLayout, extractSelected, false, null, false, null, _theme.AccentBlue);

                var capturedMuseum = museumItems.ToList();
                _cards.Add(new InteractiveCard
                {
                    Id = "museum-extract-all",
                    Bounds = TextWrapHelper.ToXnaRect(extractLayout.CardBounds),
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
            var emptyLines = CardLayoutEngine.WrapText("当前任务日志中没有进行中的任务。接到信件或公告板委托后会自动显示在这里。", m.BodyScale, w - 12, Measure);
            int lh = CardLayoutEngine.ComputeLineHeight(m.BodyScale, m.LineSpacing, Measure);
            int cur = y + 8;
            foreach (string line in emptyLines)
            {
                TextWrapHelper.DrawScaledText(b, font, line, new Vector2(x + 6, cur), _theme.TextMuted, m.BodyScale);
                cur += lh;
            }
            return cur + 20;
        }

        foreach (var q in _quests)
        {
            int maxLv = q.MaxRevealLevel;
            int level = Math.Min(GetRevealLevel($"quest:{q.Key}"), maxLv);
            bool selected = _cards.Count == _selectedIndex;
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

            string pinLabel = Game1.options.gamepadControls
                ? (q.IsPinned ? "[X]追踪中" : "[X]追踪")
                : (q.IsPinned ? "追踪中" : "追踪");
            string titleWithProgress = maxLv > 1 ? $"{q.Title} ({level}/{maxLv})" : q.Title;
            var spec = new CardSpec
            {
                Title = titleWithProgress,
                ActionButtonLabel = pinLabel,
                BodyBlocks = blocks
            };

            var layout = CardLayoutEngine.LayoutCard(spec, x, y, w, m, Measure);
            Color questAccent = q.NeededForBundle ? _theme.AccentAlert : (q.IsPinned ? _theme.AccentGold : _theme.AccentBlue);
            RenderCard(b, font, layout, selected, q.NeededForBundle, pinLabel, q.IsPinned, _theme.AccentGold, questAccent);

            string questKey = q.Key;
            bool wasPinned = q.IsPinned;
            int capturedMaxLv = maxLv;
            _cards.Add(new InteractiveCard
            {
                Id = questKey,
                Bounds = TextWrapHelper.ToXnaRect(layout.CardBounds),
                SecondaryBounds = layout.ActionButtonBounds.HasValue ? TextWrapHelper.ToXnaRect(layout.ActionButtonBounds.Value) : Rectangle.Empty,
                PrimaryAction = () =>
                {
                    if (capturedMaxLv > 1)
                        CycleRevealLevel($"quest:{questKey}", capturedMaxLv);
                },
                SecondaryAction = () =>
                {
                    _config.PinnedQuestKey = wasPinned ? "" : questKey;
                    _saveConfig();
                    RefreshLiveState();
                    Game1.playSound("coin");
                }
            });

            y += layout.CardBounds.Height + m.CardGap;
        }

        return y;
    }

    private int DrawNpcsTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);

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
        var toggleLayout = CardLayoutEngine.LayoutCard(toggleSpec, x, y, w, m, Measure);
        bool toggleSelected = _cards.Count == _selectedIndex;
        RenderCard(b, font, toggleLayout, toggleSelected, false, null, false, null, _theme.AccentBlue);
        _cards.Add(new InteractiveCard
        {
            Id = "npc-toggle-all",
            Bounds = TextWrapHelper.ToXnaRect(toggleLayout.CardBounds),
            PrimaryAction = () =>
            {
                _showAllNpcs = !_showAllNpcs;
                _scrollOffset = 0;
                Game1.playSound("smallSelect");
            }
        });
        y += toggleLayout.CardBounds.Height + m.CardGap;

        foreach (var npc in visibleNpcs)
        {
            bool expanded = _expandedNpcIds.Contains(npc.InternalName);
            bool selected = _cards.Count == _selectedIndex;
            var blocks = new List<TextBlockSpec>();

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

            string trackLabel = Game1.options.gamepadControls
                ? (npc.IsTracked ? "[X]已关注" : "[X]+关注")
                : (npc.IsTracked ? "已关注" : "+关注");
            var spec = new CardSpec
            {
                HeaderTag = npc.IsBirthdayToday ? "生日" : "",
                Title = npc.DisplayName,
                FriendshipHearts = npc.FriendshipHearts,
                ActionButtonLabel = trackLabel,
                BodyBlocks = blocks
            };

            var layout = CardLayoutEngine.LayoutCard(spec, x, y, w, m, Measure);
            Color npcAccent = npc.IsBirthdayToday ? _theme.AccentAlert : (npc.IsTracked ? _theme.AccentGreen : _theme.TextTitle);
            RenderCard(b, font, layout, selected, npc.IsBirthdayToday, trackLabel, npc.IsTracked, _theme.AccentGreen, npcAccent);

            string internalName = npc.InternalName;
            _cards.Add(new InteractiveCard
            {
                Id = internalName,
                Bounds = TextWrapHelper.ToXnaRect(layout.CardBounds),
                SecondaryBounds = layout.ActionButtonBounds.HasValue ? TextWrapHelper.ToXnaRect(layout.ActionButtonBounds.Value) : Rectangle.Empty,
                PrimaryAction = () =>
                {
                    if (!_expandedNpcIds.Add(internalName))
                        _expandedNpcIds.Remove(internalName);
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
                    bool extractSelected = _cards.Count == _selectedIndex;
                    string qTag = RemoteGiftExtractor.FormatQualitySuffix(bestExtract.Quality);
                    string actionHint = Game1.options.gamepadControls ? "[A] " : "> ";
                    string titleText = bestExtract.IsCautioned
                        ? $"{actionHint}取出慎送礼：{bestExtract.DisplayName}{qTag} ({bestExtract.CautionReason}·{bestExtract.SourceLabel})"
                        : $"{actionHint}取出推荐礼：{bestExtract.DisplayName}{qTag} ({bestExtract.SourceLabel})";
                    var extractSpec = new CardSpec { Title = titleText };
                    var extractLayout = CardLayoutEngine.LayoutCard(extractSpec, x, y, w, m, Measure);
                    Color accent = bestExtract.IsCautioned ? _theme.AccentGold : _theme.AccentGreen;
                    RenderCard(b, font, extractLayout, extractSelected, false, null, false, null, accent);

                    var capturedGift = bestExtract;
                    _cards.Add(new InteractiveCard
                    {
                        Id = $"extract:{internalName}",
                        Bounds = TextWrapHelper.ToXnaRect(extractLayout.CardBounds),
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

    private int DrawAdvisorTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);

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
            bool selected = _cards.Count == _selectedIndex;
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
                Title = btnTitle
            };

            var layout = CardLayoutEngine.LayoutCard(spec, x, y, w, m, Measure);
            RenderCard(b, font, layout, selected, false, null, false, null, _theme.AccentPurple);

            var capturedPreset = preset;
            _cards.Add(new InteractiveCard
            {
                Id = $"ai:{capturedPreset}",
                Bounds = TextWrapHelper.ToXnaRect(layout.CardBounds),
                PrimaryAction = () => TriggerAiAdvisor(capturedPreset, forceRefresh: false),
                SecondaryAction = () => TriggerAiAdvisor(capturedPreset, forceRefresh: true)
            });

            y += layout.CardBounds.Height + 6;
        }

        // 回复展示卡：常驻展示当日上次生成的建议，标注生成时间与方向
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

        var replySpec = new CardSpec
        {
            Title = replyTitle,
            BodyBlocks = new List<TextBlockSpec>
            {
                new() { Text = replyBody, Scale = m.BodyScale, ColorRole = "primary" }
            }
        };
        var replyLayout = CardLayoutEngine.LayoutCard(replySpec, x, y, w, m, Measure);
        RenderCard(b, font, replyLayout, false, false, null, false, null, _theme.AccentPurple);

        return y + replyLayout.CardBounds.Height + 8;
    }

    private static string FormatGiftMatch(GiftMatchItem item)
    {
        if (item.IsLoved && item.IsCautioned)
            return $"{item.DisplayName}(最爱·{item.CautionReason})";
        if (item.IsLoved)
            return $"{item.DisplayName}(最爱)";
        if (item.IsCautioned)
            return $"{item.DisplayName}({item.CautionReason})";
        return item.DisplayName;
    }
}
