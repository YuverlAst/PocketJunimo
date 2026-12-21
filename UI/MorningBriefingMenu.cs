using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using PocketJunimo.Core;
using StardewValley;
using StardewValley.Menus;

namespace PocketJunimo.UI;

/// <summary>
/// 起床自动淡入的「像素手机晨间锁屏推送」（与主界面 100% 同款炭灰金属像素机身）。
/// </summary>
public sealed class MorningBriefingMenu : IClickableMenu
{
    private readonly PhoneTheme _theme;
    private readonly Action _reloadTheme;
    private readonly DayContextSnapshot _dayCtx;
    private readonly IReadOnlyList<ProgressiveTip> _tips;
    private readonly IReadOnlyList<QuestAdvice> _quests;
    private readonly List<NpcProfile> _focusNpcs;
    private readonly Action _openFullPhone;
    private readonly InputNavigationGuard _inputGuard = new();

    private Rectangle _openButton;
    private Rectangle _closeButton;
    private Rectangle _homeButton;
    private Rectangle _npcLineBounds;
    private int _focusNpcIndex;
    private bool _npcLineHovered;
    private bool _homeHovered;
    private int _focusedButton;
    private int _lastMouseX = -1;
    private int _lastMouseY = -1;

    public MorningBriefingMenu(
        PhoneTheme theme,
        Action reloadTheme,
        DayContextSnapshot dayCtx,
        IReadOnlyList<ProgressiveTip> tips,
        IReadOnlyList<QuestAdvice> quests,
        IReadOnlyList<NpcProfile> npcs,
        Action openFullPhone)
    {
        _theme = theme;
        _reloadTheme = reloadTheme;
        _dayCtx = dayCtx;
        _tips = tips;
        _quests = quests;
        _focusNpcs = AdvisorRuleEngine.OrderMorningFocusNpcs(npcs, dayCtx.DayOfMonth, dayCtx.Year);
        _openFullPhone = openFullPhone;
        RecalculateLayout();
    }

    private void CycleFocusNpc(int delta)
    {
        if (_focusNpcs.Count <= 1)
            return;
        _focusNpcIndex = (_focusNpcIndex + delta + _focusNpcs.Count) % _focusNpcs.Count;
        Game1.playSound("shiny4");
    }

    private void RecalculateLayout()
    {
        int vw = Game1.uiViewport.Width;
        int vh = Game1.uiViewport.Height;
        var m = _theme.Metrics;

        this.width = Math.Min(m.BriefingWidth, vw - 48);
        this.height = Math.Min(m.BriefingMaxHeight + 80, vh - 64);
        int marginX = Math.Max(16, m.PanelMarginX);
        this.xPositionOnScreen = string.Equals(m.PanelDock, "center", StringComparison.OrdinalIgnoreCase)
            ? Math.Max(24, (vw - this.width) / 2)
            : (string.Equals(m.PanelDock, "right", StringComparison.OrdinalIgnoreCase)
                ? Math.Max(24, vw - this.width - marginX)
                : marginX);
        this.yPositionOnScreen = Math.Max(32, (vh - this.height) / 2);

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        int sideMargin = 22;
        int innerLeft = this.xPositionOnScreen + sideMargin;
        int innerW = this.width - sideMargin * 2;
        int btnH = 36;
        int bottomChrome = _theme.IsNativeWoodStyle ? 18 : 32;
        int btnY = this.yPositionOnScreen + this.height - bottomChrome - btnH - 8;
        int gap = 12;
        int halfW = (innerW - gap) / 2;
        _openButton = new Rectangle(innerLeft, btnY, halfW, btnH);
        _closeButton = new Rectangle(innerLeft + halfW + gap, btnY, halfW, btnH);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        RecalculateLayout();
    }

    public void TriggerGamepadFocusButton(int buttonIndex)
    {
        if (!_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
            return;
        _focusedButton = Math.Clamp(buttonIndex, 0, 1);
        Game1.playSound("shiny4");
    }

    public void TriggerGamepadCycleNpc(int delta)
    {
        CycleFocusNpc(delta);
    }

    public void TriggerGamepadClose()
    {
        Game1.playSound("bigDeSelect");
        this.exitThisMenuNoSound();
    }

    public void TriggerGamepadPrimaryAction()
    {
        if (!_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
            return;
        if (_focusedButton == 0)
        {
            Game1.playSound("smallSelect");
            this.exitThisMenuNoSound();
            _openFullPhone();
        }
        else
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
        }
    }

    public void TriggerGamepadSecondaryAction()
    {
        CycleFocusNpc(1);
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
        // 手柄 A 键被星露谷转成 receiveLeftClick 时，直接触发当前焦点按钮，不受残留虚拟光标影响
        if (IsGamepadButtonPressed(Buttons.A))
        {
            if (!_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
                return;
            if (_focusedButton == 0)
            {
                Game1.playSound("smallSelect");
                this.exitThisMenuNoSound();
                _openFullPhone();
            }
            else
            {
                Game1.playSound("bigDeSelect");
                this.exitThisMenuNoSound();
            }
            return;
        }

        if (_focusNpcs.Count > 1 && !_npcLineBounds.IsEmpty && _npcLineBounds.Contains(x, y))
        {
            CycleFocusNpc(1);
            return;
        }

        if (_openButton.Contains(x, y))
        {
            Game1.playSound("smallSelect");
            this.exitThisMenuNoSound();
            _openFullPhone();
            return;
        }

        if (!_homeButton.IsEmpty && _homeButton.Contains(x, y))
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
            return;
        }

        if (_closeButton.Contains(x, y) || !this.isWithinBounds(x, y))
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
        }
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        if (IsGamepadButtonPressed(Buttons.X))
        {
            CycleFocusNpc(1);
            return;
        }

        Game1.playSound("bigDeSelect");
        this.exitThisMenuNoSound();
    }

    public override void performHoverAction(int x, int y)
    {
        if (Game1.options.gamepadControls)
        {
            _npcLineHovered = false;
            _homeHovered = false;
            return;
        }

        _npcLineHovered = _focusNpcs.Count > 1 && !_npcLineBounds.IsEmpty && _npcLineBounds.Contains(x, y);
        _homeHovered = !_homeButton.IsEmpty && _homeButton.Contains(x, y);

        if (x == _lastMouseX && y == _lastMouseY)
            return;
        _lastMouseX = x;
        _lastMouseY = y;

        if (_openButton.Contains(x, y))
            _focusedButton = 0;
        else if (_closeButton.Contains(x, y))
            _focusedButton = 1;
    }

    public override void applyMovementKey(int direction) { }

    public override void receiveGamePadButton(Buttons b)
    {
        switch (b)
        {
            case Buttons.LeftShoulder:
                CycleFocusNpc(-1);
                break;
            case Buttons.RightShoulder:
                CycleFocusNpc(1);
                break;
            case Buttons.DPadLeft:
            case Buttons.LeftThumbstickLeft:
                if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
                {
                    _focusedButton = 0;
                    Game1.playSound("shiny4");
                }
                break;
            case Buttons.DPadRight:
            case Buttons.LeftThumbstickRight:
                if (_inputGuard.TryAcquireNavigation(Game1.ticks, Environment.TickCount64))
                {
                    _focusedButton = 1;
                    Game1.playSound("shiny4");
                }
                break;
            case Buttons.A:
                if (!_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
                    break;
                if (_focusedButton == 0)
                {
                    Game1.playSound("smallSelect");
                    this.exitThisMenuNoSound();
                    _openFullPhone();
                }
                else
                {
                    Game1.playSound("bigDeSelect");
                    this.exitThisMenuNoSound();
                }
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
        if (key == Keys.F5)
        {
            _reloadTheme();
            RecalculateLayout();
            Game1.playSound("coin");
            return;
        }

        if (key == Keys.Q)
        {
            CycleFocusNpc(-1);
            return;
        }
        if (key == Keys.E)
        {
            CycleFocusNpc(1);
            return;
        }

        if (key is Keys.Escape or Keys.B)
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
        }
        else if (key is Keys.Enter or Keys.Space)
        {
            if (!_inputGuard.TryAcquireAction(Game1.ticks, Environment.TickCount64))
                return;
            Game1.playSound("smallSelect");
            this.exitThisMenuNoSound();
            _openFullPhone();
        }
    }

    public override void draw(SpriteBatch b)
    {
        var font = Game1.smallFont;
        var m = _theme.Metrics;
        TextBoxMetrics Measure(string txt, float scale) => TextWrapHelper.MeasureGameFont(font, txt, scale);

        int innerW = this.width - 44;

        // 动态计算内容总高度，让手机锁屏推送紧凑合身
        var cards = new List<(CardLayoutResult layout, bool isAlert)>();
        int subLineH = CardLayoutEngine.ComputeLineHeight(m.BodyScale, m.LineSpacing, Measure);

        string weatherLuck = $"天气：{AdvisorRuleEngine.FormatWeatherZh(_dayCtx)}  |  运势：{AdvisorRuleEngine.FormatLuckLabel(_dayCtx.DailyLuck)}";
        if (_dayCtx.IsFestivalToday)
            weatherLuck += $"  |  {_dayCtx.FestivalName}";
        var wlLines = CardLayoutEngine.WrapText(weatherLuck, m.BodyScale, innerW, Measure);

        // 顶部留白：原生木框(58) vs 像素手机(26额头 + 32状态栏 + 10上边距)
        int topHeaderOffset = _theme.IsNativeWoodStyle ? 58 : 68;
        int cursorOffset = topHeaderOffset + wlLines.Count * subLineH + 10;

        foreach (var tip in _tips.Take(2))
        {
            var spec = new CardSpec
            {
                HeaderTag = tip.Tag,
                Title = tip.Title,
                BodyBlocks = new List<TextBlockSpec>
                {
                    new() { Text = tip.Level1, Scale = m.BodyScale, ColorRole = "primary" }
                }
            };
            var laid = CardLayoutEngine.LayoutCard(spec, 0, cursorOffset, innerW, m, Measure);
            cards.Add((laid, tip.IsSpecialAlert));
            cursorOffset += laid.CardBounds.Height + m.CardGap;
        }

        var pinnedQuest = _quests.FirstOrDefault(q => q.IsPinned);
        List<string>? questLines = null;
        int questOffsetY = cursorOffset;
        if (pinnedQuest is not null)
        {
            string stockPart = !string.IsNullOrWhiteSpace(pinnedQuest.TargetItemName)
                ? $"{pinnedQuest.TargetItemName} 背包{pinnedQuest.BackpackCount}/仓库{pinnedQuest.TotalOwned - pinnedQuest.BackpackCount}"
                : pinnedQuest.HintLevel1;
            string npcPart = !string.IsNullOrWhiteSpace(pinnedQuest.TargetNpcDisplayName)
                ? $" | 交{pinnedQuest.TargetNpcDisplayName}"
                : "";
            string qLine = $"追踪 · {pinnedQuest.Title}：{stockPart}{npcPart}";
            questLines = CardLayoutEngine.WrapText(qLine, m.CaptionScale, innerW, Measure);
            int qLineH = CardLayoutEngine.ComputeLineHeight(m.CaptionScale, 4, Measure);
            cursorOffset += questLines.Count * qLineH + 6;
        }

        var focusNpc = _focusNpcs.Count > 0 ? _focusNpcs[_focusNpcIndex % _focusNpcs.Count] : null;
        List<string>? npcLines = null;
        int npcOffsetY = cursorOffset;
        int npcBlockH = 0;
        if (focusNpc is not null)
        {
            string bdayTag = focusNpc.IsBirthdayToday ? "（今日生日）" : "";
            var bestGift = AdvisorRuleEngine.PickPreferredGift(focusNpc, out var cautionedGift);
            string giftText = bestGift is not null
                ? $"可送：{bestGift.DisplayName}（{bestGift.SourceLabel}）"
                : (cautionedGift is not null
                    ? $"仅有慎送：{cautionedGift.DisplayName}（{cautionedGift.CautionReason}·{cautionedGift.SourceLabel}）"
                    : "暂无现成喜爱礼物");
            string switchHint = _focusNpcs.Count > 1
                ? (Game1.options.gamepadControls
                    ? $"({_focusNpcIndex + 1}/{_focusNpcs.Count} LB/RB切)"
                    : $"({_focusNpcIndex + 1}/{_focusNpcs.Count} 点此切)")
                : "";
            string npcLine = $"关注{switchHint} · {focusNpc.DisplayName}{bdayTag}：{focusNpc.CurrentLocationName} | {giftText}";
            npcLines = CardLayoutEngine.WrapText(npcLine, m.CaptionScale, innerW, Measure);
            int npcLineH = CardLayoutEngine.ComputeLineHeight(m.CaptionScale, 4, Measure);
            npcBlockH = npcLines.Count * npcLineH;
            cursorOffset += npcBlockH + 8;
        }

        int desiredHeight = Math.Min(cursorOffset + (_theme.IsNativeWoodStyle ? 70 : 82), Game1.uiViewport.Height - 48);
        if (this.height != desiredHeight)
        {
            this.height = desiredHeight;
            this.yPositionOnScreen = Math.Max(24, (Game1.uiViewport.Height - this.height) / 2);
            UpdateButtons();
        }

        var outer = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);
        Rectangle statusBarRect;
        if (_theme.IsNativeWoodStyle)
        {
            TextWrapHelper.DrawNativeWoodPanel(b, outer, drawShadow: true);
            _homeButton = Rectangle.Empty;
            statusBarRect = new Rectangle(outer.X + 22, outer.Y + 18, outer.Width - 44, 26);
        }
        else
        {
            var chassis = TextWrapHelper.DrawPixelPhoneChassis(b, outer, _dayCtx, _theme, _homeHovered);
            _homeButton = chassis.HomeButtonRect;
            statusBarRect = chassis.StatusBarRect;
        }

        // 底部双按钮像素底座
        TextWrapHelper.DrawSoftCard(b, _openButton, _focusedButton == 0 ? _theme.AccentGreen : Color.Lerp(_theme.AccentGreen, Color.White, 0.15f), _focusedButton == 0 ? _theme.SelectedBorder : _theme.AccentGreen, _focusedButton == 0 ? 2 : 1);
        TextWrapHelper.DrawSoftCard(b, _closeButton, _focusedButton == 1 ? _theme.CardSelectedBg : (_theme.IsNativeWoodStyle ? _theme.CardBg : Color.White), _focusedButton == 1 ? _theme.SelectedBorder : _theme.CardBorder, _focusedButton == 1 ? 2 : 1);

        // 切换平滑采样绘制缩放中文字体
        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

        // 1. 状态栏标题（原生木框模式与下方天气栏统一左对齐与字号）
        string statusTitle = $"晨间推送 · {AdvisorRuleEngine.FormatSeasonZh(_dayCtx.Season)}{_dayCtx.DayOfMonth}日";
        float titleScale = _theme.IsNativeWoodStyle ? m.BodyScale : m.CaptionScale;
        var stSz = TextWrapHelper.MeasureGameFont(font, statusTitle, titleScale);
        int titleX = _theme.IsNativeWoodStyle ? statusBarRect.X : statusBarRect.X + 8;
        TextWrapHelper.DrawScaledText(b, font, statusTitle, new Vector2(titleX, statusBarRect.Center.Y - stSz.Height / 2f), _theme.StatusBarText, titleScale);
        if (_theme.IsNativeWoodStyle)
            b.Draw(Game1.staminaRect, new Rectangle(statusBarRect.X, statusBarRect.Bottom + 3, statusBarRect.Width, 1), _theme.CardDivider * 0.75f);

        int contentX = outer.X + 22;
        int curY = statusBarRect.Bottom + 10;

        // 2. 天气与运势
        foreach (string line in wlLines)
        {
            TextWrapHelper.DrawScaledText(b, font, line, new Vector2(contentX, curY), _theme.TextTitle, m.BodyScale);
            curY += subLineH;
        }
        b.Draw(Game1.staminaRect, new Rectangle(contentX, curY + 2, innerW, 1), _theme.CardDivider);

        // 3. 精简纯净白卡片（左侧 3px 语义色标条）
        foreach (var (laid, isAlert) in cards)
        {
            if (outer.Y + laid.CardBounds.Bottom > _openButton.Y - 8)
                break;

            var cardRect = new Rectangle(contentX, outer.Y + laid.CardBounds.Y, innerW, laid.CardBounds.Height);
            Color cardAccent = isAlert ? _theme.AccentAlert : _theme.AccentGreen;
            if (_theme.IsNativeWoodStyle)
            {
                b.End();
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                TextWrapHelper.DrawNativeSlotCard(b, cardRect, _theme.CardBg, isAlert ? _theme.AccentAlert : _theme.CardBorder, selected: false);
                b.End();
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
            }
            else
            {
                TextWrapHelper.DrawSoftCard(b, cardRect, _theme.CardBg, isAlert ? _theme.AccentAlert : _theme.CardBorder, 1);
                b.Draw(Game1.staminaRect, new Rectangle(cardRect.X + 1, cardRect.Y + 1, 3, Math.Max(4, cardRect.Height - 2)), cardAccent * 0.85f);
            }

            DrawOffsetBlock(b, font, laid.TitleBlock, contentX, outer.Y, _theme.IsNativeWoodStyle ? (isAlert ? _theme.AccentAlert : _theme.TextTitle) : cardAccent);
            foreach (var body in laid.BodyBlocks)
                DrawOffsetBlock(b, font, body, contentX, outer.Y, _theme.TextPrimary);
        }

        // 4. 追踪中任务摘要
        if (questLines is not null && outer.Y + questOffsetY + 18 < _openButton.Y)
        {
            int qY = outer.Y + questOffsetY;
            int qLineH = CardLayoutEngine.ComputeLineHeight(m.CaptionScale, 4, Measure);
            foreach (string line in questLines)
            {
                if (qY + qLineH > _openButton.Y - 4)
                    break;
                TextWrapHelper.DrawScaledText(b, font, line, new Vector2(contentX, qY), _theme.AccentGold, m.CaptionScale);
                qY += qLineH;
            }
        }

        // 5. 意向人物摘要（点击或手柄 LB/RB 原地切换）
        _npcLineBounds = Rectangle.Empty;
        if (npcLines is not null && outer.Y + npcOffsetY + 20 < _openButton.Y)
        {
            int npcY = outer.Y + npcOffsetY;
            int npcLineH = CardLayoutEngine.ComputeLineHeight(m.CaptionScale, 4, Measure);
            _npcLineBounds = new Rectangle(contentX - 4, npcY - 2, innerW + 8, Math.Min(npcBlockH + 4, _openButton.Y - npcY));
            Color npcColor = _npcLineHovered ? _theme.AccentBlue : _theme.TextMuted;
            foreach (string line in npcLines)
            {
                if (npcY + npcLineH > _openButton.Y - 4)
                    break;
                TextWrapHelper.DrawScaledText(b, font, line, new Vector2(contentX, npcY), npcColor, m.CaptionScale);
                npcY += npcLineH;
            }
        }

        // 6. 底部按钮文字（手柄模式精简文案，且自动收缩字号确保绝不越出按钮框）
        DrawButtonLabel(b, font, _openButton, Game1.options.gamepadControls ? "[A] 打开祝尼魔" : "打开随身祝尼魔", Color.White, m.BodyScale);
        DrawButtonLabel(b, font, _closeButton, Game1.options.gamepadControls ? "[B] 收起" : "收起 (ESC)", _theme.TextPrimary, m.BodyScale);

        b.End();
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        if (!Game1.options.hardwareCursor)
            this.drawMouse(b);
    }

    private static void DrawOffsetBlock(SpriteBatch b, SpriteFont font, LaidOutTextBlock block, int offsetX, int offsetY, Color color)
    {
        int curY = offsetY + block.Bounds.Y;
        foreach (string line in block.Lines)
        {
            if (!string.IsNullOrEmpty(line))
                TextWrapHelper.DrawScaledText(b, font, line, new Vector2(offsetX + block.Bounds.X, curY), color, block.Scale);
            curY += block.LineHeight;
        }
    }

    private static void DrawButtonLabel(SpriteBatch b, SpriteFont font, Rectangle rect, string label, Color color, float scale)
    {
        var baseSz = TextWrapHelper.MeasureGameFont(font, label, scale);
        float fittedScale = CardLayoutEngine.ComputeFittedTextScale(baseSz.Width, rect.Width, scale, horizontalPadding: 12);
        var sz = Math.Abs(fittedScale - scale) < 0.001f
            ? baseSz
            : TextWrapHelper.MeasureGameFont(font, label, fittedScale);
        TextWrapHelper.DrawScaledText(
            b,
            font,
            label,
            new Vector2(rect.Center.X - sz.Width / 2f, rect.Center.Y - sz.Height / 2f),
            color,
            fittedScale);
    }
}
