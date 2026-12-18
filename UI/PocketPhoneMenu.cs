using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using PelicanPocket.AI;
using PelicanPocket.Config;
using PelicanPocket.Core;
using StardewValley;
using StardewValley.Menus;

namespace PelicanPocket.UI;

/// <summary>
/// 极简复古像素风小手机主界面（4 个扁平标签，零多层套娃，手柄 + 键鼠双模无缝操作）。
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
    private readonly Action _saveConfig;
    private readonly Func<(DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs)> _refreshProvider;
    private readonly MultiModelAiClient _aiClient;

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
    private int _selectedIndex;
    private readonly List<InteractiveCard> _cards = new();
    private readonly Rectangle[] _tabRects = new Rectangle[4];
    private Rectangle _closeBtnRect;
    private Rectangle _viewportRect;

    // AI 参谋状态（线程安全）
    private readonly object _aiLock = new();
    private bool _aiLoading;
    private string _aiStatusHeader = "";
    private string _aiResponseText = "按下方任意场景按钮，将发送精简存档摘要向所选模型请求克制建议（平时零消耗）。";

    private static readonly string[] TabLabels = { "今日", "任务", "人物", "参谋" };
    private static readonly Color ShellColor = new(56, 42, 34);
    private static readonly Color ScreenBg = new(249, 238, 214);
    private static readonly Color CardBg = new(242, 228, 198);
    private static readonly Color CardSelectedBg = new(255, 245, 218);
    private static readonly Color BorderColor = new(142, 98, 62);
    private static readonly Color SelectedBorder = new(206, 134, 42);
    private static readonly Color TextDark = new(52, 35, 24);
    private static readonly Color TextMuted = new(116, 86, 62);
    private static readonly Color AccentGreen = new(64, 128, 72);
    private static readonly Color AccentBlue = new(66, 108, 152);
    private static readonly Color AccentAlert = new(176, 68, 42);
    private static readonly Color AccentGold = new(178, 122, 32);

    public PocketPhoneMenu(
        ModConfig config,
        Action saveConfig,
        Func<(DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs)> refreshProvider,
        MultiModelAiClient aiClient)
    {
        _config = config;
        _saveConfig = saveConfig;
        _refreshProvider = refreshProvider;
        _aiClient = aiClient;

        var snap = _refreshProvider();
        _dayCtx = snap.ctx;
        _tips = snap.tips;
        _quests = snap.quests;
        _npcs = snap.npcs;

        var ep = AiProviderPresets.Resolve(_config);
        _aiStatusHeader = $"当前模型：{ep.ProviderName} / {ep.Model}";

        RecalculateLayout();
    }

    private void RecalculateLayout()
    {
        int vw = Game1.uiViewport.Width;
        int vh = Game1.uiViewport.Height;

        this.width = Math.Min(560, vw - 40);
        this.height = Math.Min(680, vh - 56);
        this.xPositionOnScreen = Math.Max(20, vw - this.width - 36);
        this.yPositionOnScreen = Math.Max(28, (vh - this.height) / 2);

        _closeBtnRect = new Rectangle(this.xPositionOnScreen + this.width - 42, this.yPositionOnScreen + 12, 28, 26);

        int tabY = this.yPositionOnScreen + 48;
        int tabAreaW = this.width - 28;
        int tabW = (tabAreaW - 12) / 4;
        for (int i = 0; i < 4; i++)
        {
            _tabRects[i] = new Rectangle(this.xPositionOnScreen + 14 + i * (tabW + 4), tabY, tabW, 34);
        }

        _viewportRect = new Rectangle(
            this.xPositionOnScreen + 14,
            tabY + 42,
            this.width - 28,
            this.height - 134);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        RecalculateLayout();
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

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (!this.isWithinBounds(x, y) || _closeBtnRect.Contains(x, y))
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
                    card.SecondaryAction?.Invoke();
                    return;
                }

                if (card.Bounds.Contains(x, y))
                {
                    _selectedIndex = i;
                    card.PrimaryAction?.Invoke();
                    return;
                }
            }
        }
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        Game1.playSound("bigDeSelect");
        this.exitThisMenuNoSound();
    }

    public override void performHoverAction(int x, int y)
    {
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

    public override void receiveScrollWheelAction(int direction)
    {
        int delta = direction > 0 ? -48 : 48;
        _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, _maxScroll);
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
                MoveSelection(-1);
                break;
            case Buttons.DPadDown:
            case Buttons.LeftThumbstickDown:
                MoveSelection(1);
                break;
            case Buttons.A:
                if (_selectedIndex >= 0 && _selectedIndex < _cards.Count)
                    _cards[_selectedIndex].PrimaryAction?.Invoke();
                break;
            case Buttons.X:
                if (_selectedIndex >= 0 && _selectedIndex < _cards.Count)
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
                MoveSelection(-1);
                break;
            case Keys.Down:
            case Keys.S:
                MoveSelection(1);
                break;
            case Keys.Enter:
            case Keys.Space:
                if (_selectedIndex >= 0 && _selectedIndex < _cards.Count)
                    _cards[_selectedIndex].PrimaryAction?.Invoke();
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        if (_cards.Count == 0)
            return;

        _selectedIndex = Math.Clamp(_selectedIndex + delta, 0, _cards.Count - 1);
        Game1.playSound("shiny4");

        // 自动滚动确保选中卡片在可视区内
        var selectedBounds = _cards[_selectedIndex].Bounds;
        if (selectedBounds.Top < _viewportRect.Top)
            _scrollOffset = Math.Max(0, _scrollOffset - (_viewportRect.Top - selectedBounds.Top + 12));
        else if (selectedBounds.Bottom > _viewportRect.Bottom)
            _scrollOffset = Math.Min(_maxScroll, _scrollOffset + (selectedBounds.Bottom - _viewportRect.Bottom + 12));
    }

    private void TriggerAiAdvisor(AiPromptPreset preset)
    {
        lock (_aiLock)
        {
            if (_aiLoading)
                return;
            _aiLoading = true;
            _aiResponseText = "正在向参谋模型请求建议，请稍候…";
        }

        Game1.playSound("smallSelect");
        RefreshLiveState();

        var ctx = _dayCtx;
        var tips = _tips;
        var quests = _quests;
        var npcs = _npcs;
        string userPrompt = PromptContextBuilder.BuildUserPrompt(preset, ctx, tips, quests, npcs);

        _ = Task.Run(async () =>
        {
            var result = await _aiClient.AskAsync(_config, PromptContextBuilder.SystemPrompt, userPrompt).ConfigureAwait(false);
            lock (_aiLock)
            {
                _aiLoading = false;
                _aiStatusHeader = $"当前模型：{result.EndpointSummary}";
                _aiResponseText = result.Text;
            }
        });
    }

    public override void draw(SpriteBatch b)
    {
        var font = Game1.smallFont;
        var outer = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);

        // 1. 复古像素手机外壳
        TextWrapHelper.DrawPixelBorderBox(b, outer, ShellColor, new Color(34, 24, 18), 3);
        b.Draw(Game1.staminaRect, new Rectangle(outer.X + outer.Width / 2 - 30, outer.Y + 6, 60, 4), new Color(110, 88, 72));

        // 顶部状态栏
        string statusTitle = $"鹈鹕镇掌中宝 · {AdvisorRuleEngine.FormatSeasonZh(_dayCtx.Season)}{_dayCtx.DayOfMonth}日 {AdvisorRuleEngine.FormatTime(_dayCtx.TimeOfDay)}";
        b.DrawString(font, statusTitle, new Vector2(outer.X + 16, outer.Y + 15), new Color(246, 228, 192));

        // 关闭按钮
        TextWrapHelper.DrawPixelBorderBox(b, _closeBtnRect, new Color(158, 66, 48), new Color(92, 34, 24), 2);
        b.DrawString(font, "X", new Vector2(_closeBtnRect.X + 8, _closeBtnRect.Y + 2), Color.White);

        // 2. 顶部 4 个扁平 Tab
        for (int i = 0; i < 4; i++)
        {
            bool active = (int)_activeTab == i;
            Color tabBg = active ? ScreenBg : new Color(102, 78, 58);
            Color tabText = active ? TextDark : new Color(235, 220, 196);
            TextWrapHelper.DrawPixelBorderBox(b, _tabRects[i], tabBg, active ? SelectedBorder : new Color(72, 52, 38), 2);
            Vector2 sz = font.MeasureString(TabLabels[i]);
            b.DrawString(font, TabLabels[i], new Vector2(_tabRects[i].Center.X - sz.X / 2f, _tabRects[i].Center.Y - sz.Y / 2f + 1), tabText);
        }

        // 3. 屏幕内容区（带剪裁滚动）
        TextWrapHelper.DrawPixelBorderBox(b, _viewportRect, ScreenBg, BorderColor, 2);

        _cards.Clear();
        int totalHeight = DrawActiveTabContentWithScissor(b, font);
        _maxScroll = Math.Max(0, totalHeight - (_viewportRect.Height - 16));
        _scrollOffset = Math.Clamp(_scrollOffset, 0, _maxScroll);
        if (_cards.Count > 0)
            _selectedIndex = Math.Clamp(_selectedIndex, 0, _cards.Count - 1);

        // 极细滚动条
        if (_maxScroll > 0)
        {
            int trackH = _viewportRect.Height - 12;
            int thumbH = Math.Max(28, trackH * _viewportRect.Height / Math.Max(1, totalHeight));
            int thumbY = _viewportRect.Y + 6 + (int)((trackH - thumbH) * (_scrollOffset / (float)_maxScroll));
            b.Draw(Game1.staminaRect, new Rectangle(_viewportRect.Right - 7, thumbY, 4, thumbH), BorderColor);
        }

        // 4. 底部极简键位提示条（自动适配手柄/键鼠）
        string footerHint = Game1.options.gamepadControls
            ? "[LB/RB]切页  [↑↓]选择  [A]展开/确认  [X]锁定/关注  [B]收起"
            : "点击切换与展开  |  滚轮滑动  |  右键/ESC 收起";
        b.DrawString(font, footerHint, new Vector2(outer.X + 16, outer.Bottom - 32), new Color(224, 206, 176));

        if (!Game1.options.hardwareCursor)
            this.drawMouse(b);
    }

    private int DrawActiveTabContentWithScissor(SpriteBatch b, SpriteFont font)
    {
        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();

        var rasterizer = new RasterizerState { ScissorTestEnable = true };
        var innerClip = new Rectangle(_viewportRect.X + 4, _viewportRect.Y + 4, _viewportRect.Width - 10, _viewportRect.Height - 8);
        // 转换 UI 缩放后的裁剪框
        float uiScale = Game1.options.uiScale;
        var scaledClip = new Rectangle(
            (int)(innerClip.X * uiScale),
            (int)(innerClip.Y * uiScale),
            (int)(innerClip.Width * uiScale),
            (int)(innerClip.Height * uiScale));
        scaledClip = Rectangle.Intersect(scaledClip, b.GraphicsDevice.Viewport.Bounds);

        b.GraphicsDevice.ScissorRectangle = scaledClip;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, rasterizer);

        int startX = _viewportRect.X + 12;
        int contentW = _viewportRect.Width - 30;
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
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        return curY - originY + 16;
    }

    private int DrawTodayTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        int lineH = (int)Math.Ceiling(font.MeasureString("中").Y) + 2;

        // 顶部状态概览条
        string summary = $"天气：{AdvisorRuleEngine.FormatWeatherZh(_dayCtx)}  ｜  运势：{AdvisorRuleEngine.FormatLuckLabel(_dayCtx.DailyLuck)}  ｜  本季剩 {_dayCtx.DaysLeftInSeason} 天";
        var sumLines = TextWrapHelper.WrapText(font, summary, w - 16);
        var sumRect = new Rectangle(x, y, w, sumLines.Count * lineH + 14);
        TextWrapHelper.DrawPixelBorderBox(b, sumRect, new Color(236, 219, 184), BorderColor, 2);
        TextWrapHelper.DrawWrappedLines(b, font, sumLines, x + 8, y + 7, TextDark);
        y += sumRect.Height + 10;

        for (int i = 0; i < _tips.Count; i++)
        {
            var tip = _tips[i];
            int level = GetRevealLevel($"tip:{tip.Id}");
            bool selected = _cards.Count == _selectedIndex;

            var bodyLines = new List<(string text, Color color)>();
            foreach (var l in TextWrapHelper.WrapText(font, tip.Level1, w - 20))
                bodyLines.Add((l, TextDark));

            if (level >= 2 && !string.IsNullOrWhiteSpace(tip.Level2))
            {
                foreach (var l in TextWrapHelper.WrapText(font, $"[详情] {tip.Level2}", w - 20))
                    bodyLines.Add((l, AccentBlue));
            }
            if (level >= 3 && !string.IsNullOrWhiteSpace(tip.Level3))
            {
                foreach (var l in TextWrapHelper.WrapText(font, $"[策略] {tip.Level3}", w - 20))
                    bodyLines.Add((l, AccentGreen));
            }

            int cardH = 38 + bodyLines.Count * lineH + 22;
            var rect = new Rectangle(x, y, w, cardH);

            TextWrapHelper.DrawPixelBorderBox(
                b,
                rect,
                selected ? CardSelectedBg : CardBg,
                selected ? SelectedBorder : (tip.IsSpecialAlert ? AccentAlert : BorderColor),
                selected ? 3 : 2);

            Color tagBg = tip.IsSpecialAlert ? AccentAlert : AccentGreen;
            TextWrapHelper.DrawTagPill(b, font, tip.Tag, x + 10, y + 8, tagBg, Color.White);
            int tagW = (int)Math.Ceiling(font.MeasureString(tip.Tag).X) + 22;
            b.DrawString(font, tip.Title, new Vector2(x + 10 + tagW, y + 10), TextDark);

            int textY = y + 38;
            foreach (var (line, color) in bodyLines)
            {
                b.DrawString(font, line, new Vector2(x + 10, textY), color);
                textY += lineH;
            }

            string hintStep = level switch
            {
                1 => "点按展开详情 (L1/3)",
                2 => "点按展开策略建议 (L2/3)",
                _ => "点按收起至轻提示 (L3/3)"
            };
            b.DrawString(font, hintStep, new Vector2(x + 10, rect.Bottom - 22), TextMuted);

            string tipId = tip.Id;
            _cards.Add(new InteractiveCard
            {
                Id = tipId,
                Bounds = rect,
                PrimaryAction = () => CycleRevealLevel($"tip:{tipId}", 3)
            });

            y += cardH + 8;
        }

        return y;
    }

    private int DrawQuestsTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        int lineH = (int)Math.Ceiling(font.MeasureString("中").Y) + 2;

        if (_quests.Count == 0)
        {
            var emptyLines = TextWrapHelper.WrapText(font, "当前任务日志中没有进行中的任务。接到信件或公告板委托后会自动显示在这里。", w - 16);
            TextWrapHelper.DrawWrappedLines(b, font, emptyLines, x + 8, y + 10, TextMuted);
            return y + 80;
        }

        foreach (var q in _quests)
        {
            int level = GetRevealLevel($"quest:{q.Key}");
            bool selected = _cards.Count == _selectedIndex;

            var lines = new List<(string text, Color color)>();

            // 库存状态（始终展示，治进度焦虑核心）
            if (!string.IsNullOrWhiteSpace(q.TargetItemName))
            {
                string chestSummary = q.ChestHits.Count > 0
                    ? string.Join("，", q.ChestHits.Take(3).Select(h => $"{h.LocationLabel}×{h.Count}"))
                    : "仓库无";
                string stockText = $"目标：{q.TargetItemName}×{q.RequiredCount}｜背包 {q.BackpackCount}｜{chestSummary}";
                Color stockColor = q.TotalOwned >= q.RequiredCount ? AccentGreen : TextDark;
                foreach (var l in TextWrapHelper.WrapText(font, stockText, w - 20))
                    lines.Add((l, stockColor));

                if (q.NeededForBundle)
                {
                    foreach (var l in TextWrapHelper.WrapText(font, "注意：社区中心献祭目前仍缺此物品！", w - 20))
                        lines.Add((l, AccentAlert));
                }
            }

            // NPC 去向（L1 片区 / L2 完整日程）
            if (!string.IsNullOrWhiteSpace(q.TargetNpcDisplayName))
            {
                string npcText = level >= 2 && !string.IsNullOrWhiteSpace(q.NpcScheduleLevel2)
                    ? $"交付 {q.TargetNpcDisplayName} 日程：{q.NpcScheduleLevel2}"
                    : $"交付 {q.TargetNpcDisplayName}：{q.NpcAreaLevel1}";
                foreach (var l in TextWrapHelper.WrapText(font, npcText, w - 20))
                    lines.Add((l, AccentBlue));
            }

            // 获取线索 L1 -> L2 -> L3
            if (!string.IsNullOrWhiteSpace(q.HintLevel1))
            {
                foreach (var l in TextWrapHelper.WrapText(font, $"[线索] {q.HintLevel1}", w - 20))
                    lines.Add((l, TextDark));
            }
            if (level >= 2 && !string.IsNullOrWhiteSpace(q.HintLevel2))
            {
                foreach (var l in TextWrapHelper.WrapText(font, $"[获取] {q.HintLevel2}", w - 20))
                    lines.Add((l, AccentBlue));
            }
            if (level >= 3 && !string.IsNullOrWhiteSpace(q.HintLevel3))
            {
                foreach (var l in TextWrapHelper.WrapText(font, $"[策略] {q.HintLevel3}", w - 20))
                    lines.Add((l, AccentGreen));
            }

            int cardH = 40 + lines.Count * lineH + 22;
            var rect = new Rectangle(x, y, w, cardH);
            var pinBtnRect = new Rectangle(rect.Right - 84, y + 7, 74, 26);

            TextWrapHelper.DrawPixelBorderBox(
                b,
                rect,
                selected ? CardSelectedBg : CardBg,
                selected ? SelectedBorder : (q.IsPinned ? AccentGold : BorderColor),
                selected ? 3 : 2);

            string titlePrefix = q.IsPinned ? "★ " : "";
            string titleShown = titlePrefix + q.Title;
            if (font.MeasureString(titleShown).X > w - 105)
                titleShown = titleShown.Substring(0, Math.Min(titleShown.Length, 14)) + "…";
            b.DrawString(font, titleShown, new Vector2(x + 10, y + 10), q.IsPinned ? AccentGold : TextDark);

            // 锁定按钮
            TextWrapHelper.DrawPixelBorderBox(b, pinBtnRect, q.IsPinned ? AccentGold : new Color(150, 126, 98), new Color(88, 66, 44), 2);
            string pinLabel = q.IsPinned ? "已锁定" : "锁定";
            Vector2 pinSz = font.MeasureString(pinLabel);
            b.DrawString(font, pinLabel, new Vector2(pinBtnRect.Center.X - pinSz.X / 2f, pinBtnRect.Center.Y - pinSz.Y / 2f), Color.White);

            int textY = y + 40;
            foreach (var (line, color) in lines)
            {
                b.DrawString(font, line, new Vector2(x + 10, textY), color);
                textY += lineH;
            }

            string hintStep = level switch
            {
                1 => "点按展开精确获取与日程 (L1/3)",
                2 => "点按展开策略与献祭取舍 (L2/3)",
                _ => "点按收起至轻线索 (L3/3)"
            };
            b.DrawString(font, hintStep, new Vector2(x + 10, rect.Bottom - 22), TextMuted);

            string questKey = q.Key;
            bool wasPinned = q.IsPinned;
            _cards.Add(new InteractiveCard
            {
                Id = questKey,
                Bounds = rect,
                SecondaryBounds = pinBtnRect,
                PrimaryAction = () => CycleRevealLevel($"quest:{questKey}", 3),
                SecondaryAction = () =>
                {
                    _config.PinnedQuestKey = wasPinned ? "" : questKey;
                    _saveConfig();
                    RefreshLiveState();
                    Game1.playSound("coin");
                }
            });

            y += cardH + 8;
        }

        return y;
    }

    private int DrawNpcsTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        int lineH = (int)Math.Ceiling(font.MeasureString("中").Y) + 2;

        // 顶部提示 + 展开全部村民切换按钮
        int trackedCount = _npcs.Count(n => n.IsTracked);
        var visibleNpcs = _showAllNpcs
            ? _npcs
            : _npcs.Where(n => n.IsTracked || n.IsBirthdayToday).Take(12).ToList();

        if (!_showAllNpcs && visibleNpcs.Count == 0)
            visibleNpcs = _npcs.Take(6).ToList();

        string filterLabel = _showAllNpcs
            ? $"显示全部村民 ({_npcs.Count}) · 点此切回关注列表"
            : $"已关注 {trackedCount} 人 · 点此展开全部村民以便添加关注";
        var toggleRect = new Rectangle(x, y, w, 32);
        bool toggleSelected = _cards.Count == _selectedIndex;
        TextWrapHelper.DrawPixelBorderBox(b, toggleRect, toggleSelected ? CardSelectedBg : new Color(234, 216, 180), toggleSelected ? SelectedBorder : BorderColor, 2);
        b.DrawString(font, filterLabel, new Vector2(x + 10, y + 6), AccentBlue);
        _cards.Add(new InteractiveCard
        {
            Id = "npc-toggle-all",
            Bounds = toggleRect,
            PrimaryAction = () =>
            {
                _showAllNpcs = !_showAllNpcs;
                _scrollOffset = 0;
                Game1.playSound("smallSelect");
            }
        });
        y += 40;

        foreach (var npc in visibleNpcs)
        {
            bool expanded = _expandedNpcIds.Contains(npc.InternalName);
            bool selected = _cards.Count == _selectedIndex;

            var lines = new List<(string text, Color color)>();

            // 去向（默认 L1，展开 L2 完整日程）
            string locLine = expanded ? $"今日日程：{npc.ScheduleDetailLevel2}" : npc.ScheduleSummaryLevel1;
            foreach (var l in TextWrapHelper.WrapText(font, locLine, w - 20))
                lines.Add((l, TextDark));

            // 参考 Lookup Anything：优先直接展示背包已有 + 仓库已有
            string bpText = npc.BackpackGifts.Count > 0
                ? "背包可送：" + string.Join("、", npc.BackpackGifts.Take(4).Select(FormatGiftMatch))
                : "背包可送：无";
            foreach (var l in TextWrapHelper.WrapText(font, bpText, w - 20))
                lines.Add((l, npc.BackpackGifts.Count > 0 ? AccentGreen : TextMuted));

            string stText = npc.StorageGifts.Count > 0
                ? "仓库可送：" + string.Join("；", npc.StorageGifts.Take(3).Select(g => $"{FormatGiftMatch(g)}({g.SourceLabel})"))
                : "仓库可送：无";
            foreach (var l in TextWrapHelper.WrapText(font, stText, w - 20))
                lines.Add((l, npc.StorageGifts.Count > 0 ? AccentBlue : TextMuted));

            // 按需展开：暂无但 TA 最爱/喜欢的物品
            if (expanded)
            {
                if (npc.UnownedLovedGifts.Count > 0)
                {
                    foreach (var l in TextWrapHelper.WrapText(font, "暂无但最爱：" + string.Join("、", npc.UnownedLovedGifts), w - 20))
                        lines.Add((l, AccentAlert));
                }
                if (npc.UnownedLikedGifts.Count > 0)
                {
                    foreach (var l in TextWrapHelper.WrapText(font, "暂无但喜欢：" + string.Join("、", npc.UnownedLikedGifts), w - 20))
                        lines.Add((l, TextMuted));
                }
            }

            int cardH = 38 + lines.Count * lineH + 22;
            var rect = new Rectangle(x, y, w, cardH);
            var trackBtnRect = new Rectangle(rect.Right - 84, y + 6, 74, 26);

            TextWrapHelper.DrawPixelBorderBox(
                b,
                rect,
                selected ? CardSelectedBg : CardBg,
                selected ? SelectedBorder : (npc.IsBirthdayToday ? AccentAlert : BorderColor),
                selected ? 3 : 2);

            string nameHeader = $"{npc.DisplayName}  ♥{npc.FriendshipHearts}" + (npc.IsBirthdayToday ? "  [今日生日]" : "");
            b.DrawString(font, nameHeader, new Vector2(x + 10, y + 9), npc.IsBirthdayToday ? AccentAlert : TextDark);

            TextWrapHelper.DrawPixelBorderBox(b, trackBtnRect, npc.IsTracked ? AccentGreen : new Color(150, 126, 98), new Color(72, 54, 38), 2);
            string trackLabel = npc.IsTracked ? "已关注" : "+关注";
            Vector2 tSz = font.MeasureString(trackLabel);
            b.DrawString(font, trackLabel, new Vector2(trackBtnRect.Center.X - tSz.X / 2f, trackBtnRect.Center.Y - tSz.Y / 2f), Color.White);

            int textY = y + 38;
            foreach (var (line, color) in lines)
            {
                b.DrawString(font, line, new Vector2(x + 10, textY), color);
                textY += lineH;
            }

            b.DrawString(
                font,
                expanded ? "点按收起未拥有礼物与详细日程" : "点按展开完整日程与未拥有喜爱礼物",
                new Vector2(x + 10, rect.Bottom - 22),
                TextMuted);

            string internalName = npc.InternalName;
            _cards.Add(new InteractiveCard
            {
                Id = internalName,
                Bounds = rect,
                SecondaryBounds = trackBtnRect,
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

            y += cardH + 8;
        }

        return y;
    }

    private int DrawAdvisorTab(SpriteBatch b, SpriteFont font, int x, int y, int w)
    {
        int lineH = (int)Math.Ceiling(font.MeasureString("中").Y) + 2;

        string statusHeader;
        string responseText;
        bool isLoading;
        lock (_aiLock)
        {
            statusHeader = _aiStatusHeader;
            responseText = _aiResponseText;
            isLoading = _aiLoading;
        }

        // 模型状态条
        var infoLines = TextWrapHelper.WrapText(font, $"{statusHeader}（可在 GMCM 中自由切换 DeepSeek / OpenAI / Gemini / Claude 等）", w - 16);
        var infoRect = new Rectangle(x, y, w, infoLines.Count * lineH + 12);
        TextWrapHelper.DrawPixelBorderBox(b, infoRect, new Color(236, 219, 184), BorderColor, 2);
        TextWrapHelper.DrawWrappedLines(b, font, infoLines, x + 8, y + 6, TextMuted);
        y += infoRect.Height + 10;

        // 3 个零打字快捷参谋按钮
        var presets = new (AiPromptPreset preset, string title, string desc)[]
        {
            (AiPromptPreset.TodayRoute, "规划今日顺路安排", "结合此刻位置、剩余时间、体力与任务给轻松路线"),
            (AiPromptPreset.PriorityAndBundle, "近期防错过优先级", "结合本季剩余天数与节点，提醒最不该漏的事"),
            (AiPromptPreset.DecisionTradeoff, "手头资源与任务取舍", "结合金钱、任务与背包状态给一条省心策略")
        };

        foreach (var (preset, title, desc) in presets)
        {
            bool selected = _cards.Count == _selectedIndex;
            var descLines = TextWrapHelper.WrapText(font, desc, w - 20);
            int btnH = 34 + descLines.Count * lineH + 6;
            var rect = new Rectangle(x, y, w, btnH);

            TextWrapHelper.DrawPixelBorderBox(
                b,
                rect,
                selected ? CardSelectedBg : CardBg,
                selected ? SelectedBorder : AccentBlue,
                selected ? 3 : 2);

            b.DrawString(font, isLoading ? $"⏳ {title}" : $"▶ {title}", new Vector2(x + 10, y + 8), AccentBlue);
            TextWrapHelper.DrawWrappedLines(b, font, descLines, x + 10, y + 34, TextMuted);

            var capturedPreset = preset;
            _cards.Add(new InteractiveCard
            {
                Id = $"ai:{capturedPreset}",
                Bounds = rect,
                PrimaryAction = () => TriggerAiAdvisor(capturedPreset)
            });

            y += btnH + 8;
        }

        // AI 回复区域
        var respLines = TextWrapHelper.WrapText(font, responseText, w - 20);
        int respH = Math.Max(110, 32 + respLines.Count * lineH + 14);
        var respRect = new Rectangle(x, y + 4, w, respH);
        TextWrapHelper.DrawPixelBorderBox(b, respRect, new Color(255, 250, 236), BorderColor, 2);
        b.DrawString(font, "参谋建议", new Vector2(x + 10, respRect.Y + 8), AccentGreen);
        TextWrapHelper.DrawWrappedLines(b, font, respLines, x + 10, respRect.Y + 34, TextDark);

        return respRect.Bottom + 8;
    }

    private static string FormatGiftMatch(GiftMatchItem item)
    {
        return item.IsLoved ? $"★{item.DisplayName}" : item.DisplayName;
    }
}
