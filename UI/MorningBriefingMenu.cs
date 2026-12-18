using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using PelicanPocket.Core;
using StardewValley;
using StardewValley.Menus;

namespace PelicanPocket.UI;

/// <summary>
/// 起床自动淡入的极简「晨间推送卡片」。
/// 保持克制：只展示 4~5 行要点，手柄 B / 右键 / 点外侧秒关，A / 左键展开完整小手机。
/// </summary>
public sealed class MorningBriefingMenu : IClickableMenu
{
    private readonly DayContextSnapshot _dayCtx;
    private readonly IReadOnlyList<ProgressiveTip> _tips;
    private readonly IReadOnlyList<NpcProfile> _npcs;
    private readonly Action _openFullPhone;

    private Rectangle _openButton;
    private Rectangle _closeButton;
    private int _focusedButton; // 0 = 展开, 1 = 关闭

    private static readonly Color ShellColor = new(56, 42, 34);
    private static readonly Color ScreenBg = new(249, 238, 214);
    private static readonly Color CardBg = new(240, 224, 192);
    private static readonly Color BorderColor = new(138, 96, 62);
    private static readonly Color TextDark = new(52, 35, 24);
    private static readonly Color TextMuted = new(115, 86, 62);
    private static readonly Color AccentGreen = new(64, 128, 72);
    private static readonly Color AccentAlert = new(176, 68, 42);

    public MorningBriefingMenu(
        DayContextSnapshot dayCtx,
        IReadOnlyList<ProgressiveTip> tips,
        IReadOnlyList<NpcProfile> npcs,
        Action openFullPhone)
    {
        _dayCtx = dayCtx;
        _tips = tips;
        _npcs = npcs;
        _openFullPhone = openFullPhone;
        RecalculateLayout();
    }

    private void RecalculateLayout()
    {
        int vw = Game1.uiViewport.Width;
        int vh = Game1.uiViewport.Height;

        this.width = Math.Min(450, vw - 48);
        this.height = Math.Min(430, vh - 80);
        this.xPositionOnScreen = Math.Max(24, vw - this.width - 36);
        this.yPositionOnScreen = Math.Max(40, (vh - this.height) / 2);

        int btnY = this.yPositionOnScreen + this.height - 58;
        int halfW = (this.width - 44) / 2;
        _openButton = new Rectangle(this.xPositionOnScreen + 16, btnY, halfW, 40);
        _closeButton = new Rectangle(this.xPositionOnScreen + 28 + halfW, btnY, halfW, 40);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        RecalculateLayout();
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (_openButton.Contains(x, y))
        {
            Game1.playSound("smallSelect");
            this.exitThisMenuNoSound();
            _openFullPhone();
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
        Game1.playSound("bigDeSelect");
        this.exitThisMenuNoSound();
    }

    public override void performHoverAction(int x, int y)
    {
        if (_openButton.Contains(x, y))
            _focusedButton = 0;
        else if (_closeButton.Contains(x, y))
            _focusedButton = 1;
    }

    public override void receiveGamePadButton(Buttons b)
    {
        switch (b)
        {
            case Buttons.DPadLeft:
            case Buttons.LeftThumbstickLeft:
                _focusedButton = 0;
                Game1.playSound("shiny4");
                break;
            case Buttons.DPadRight:
            case Buttons.LeftThumbstickRight:
                _focusedButton = 1;
                Game1.playSound("shiny4");
                break;
            case Buttons.A:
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
        if (key is Keys.Escape or Keys.B)
        {
            Game1.playSound("bigDeSelect");
            this.exitThisMenuNoSound();
        }
        else if (key is Keys.Enter or Keys.Space)
        {
            Game1.playSound("smallSelect");
            this.exitThisMenuNoSound();
            _openFullPhone();
        }
    }

    public override void draw(SpriteBatch b)
    {
        var font = Game1.smallFont;
        var outer = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);

        // 复古手机窄外框
        TextWrapHelper.DrawPixelBorderBox(b, outer, ShellColor, new Color(34, 24, 18), 3);

        // 顶部极窄状态栏 + 像素听筒点缀
        b.Draw(Game1.staminaRect, new Rectangle(outer.X + outer.Width / 2 - 26, outer.Y + 8, 52, 4), new Color(110, 88, 72));
        string header = $"晨间推送 · 第{_dayCtx.Year}年 {AdvisorRuleEngine.FormatSeasonZh(_dayCtx.Season)}{_dayCtx.DayOfMonth}日";
        b.DrawString(font, header, new Vector2(outer.X + 16, outer.Y + 18), new Color(245, 226, 188));

        // 屏幕内区
        var screen = new Rectangle(outer.X + 10, outer.Y + 46, outer.Width - 20, outer.Height - 56);
        TextWrapHelper.DrawPixelBorderBox(b, screen, ScreenBg, BorderColor, 2);

        int padX = screen.X + 14;
        int contentW = screen.Width - 28;
        int curY = screen.Y + 12;

        // 1. 天气 & 运势条
        string weatherLuck = $"天气：{AdvisorRuleEngine.FormatWeatherZh(_dayCtx)}   运势：{AdvisorRuleEngine.FormatLuckLabel(_dayCtx.DailyLuck)}";
        if (_dayCtx.IsFestivalToday)
            weatherLuck += $"   节日：{_dayCtx.FestivalName}";
        var wlLines = TextWrapHelper.WrapText(font, weatherLuck, contentW);
        curY = TextWrapHelper.DrawWrappedLines(b, font, wlLines, padX, curY, TextDark) + 6;

        // 分割线
        b.Draw(Game1.staminaRect, new Rectangle(padX, curY, contentW, 2), new Color(214, 192, 158));
        curY += 10;

        // 2. 特殊节点 / 优先提示（最多 2 条，极简不刷屏）
        var topTips = _tips.Take(2).ToList();
        foreach (var tip in topTips)
        {
            if (curY > _openButton.Y - 78)
                break;

            var cardLines = TextWrapHelper.WrapText(font, tip.Level1, contentW - 16);
            int lineH = (int)Math.Ceiling(font.MeasureString("中").Y) + 2;
            int cardH = 32 + cardLines.Count * lineH + 8;

            var cardRect = new Rectangle(padX, curY, contentW, cardH);
            TextWrapHelper.DrawPixelBorderBox(b, cardRect, CardBg, tip.IsSpecialAlert ? AccentAlert : BorderColor, 2);

            Color tagColor = tip.IsSpecialAlert ? AccentAlert : AccentGreen;
            TextWrapHelper.DrawTagPill(b, font, tip.Tag, padX + 8, curY + 6, tagColor, Color.White);
            int tagW = (int)Math.Ceiling(font.MeasureString(tip.Tag).X) + 24;
            b.DrawString(font, tip.Title, new Vector2(padX + 8 + tagW, curY + 8), TextDark);

            TextWrapHelper.DrawWrappedLines(b, font, cardLines, padX + 8, curY + 34, TextDark);
            curY += cardH + 8;
        }

        // 3. 意向攻略 NPC 一行摘要
        var focusNpc = _npcs.FirstOrDefault(n => n.IsBirthdayToday)
            ?? _npcs.FirstOrDefault(n => n.IsTracked);
        if (focusNpc is not null && curY < _openButton.Y - 46)
        {
            string bdayTag = focusNpc.IsBirthdayToday ? "【今日生日】" : "";
            var bestGift = focusNpc.BackpackGifts.FirstOrDefault() ?? focusNpc.StorageGifts.FirstOrDefault();
            string giftText = bestGift is not null
                ? $"可送：{bestGift.DisplayName}（{bestGift.SourceLabel}）"
                : "背包/箱子暂无现成喜爱礼物";
            string npcLine = $"关注人物 {focusNpc.DisplayName}{bdayTag}：{focusNpc.ScheduleSummaryLevel1}；{giftText}";
            var npcLines = TextWrapHelper.WrapText(font, npcLine, contentW);
            TextWrapHelper.DrawWrappedLines(b, font, npcLines.Take(2).ToList(), padX, curY, TextMuted);
        }

        // 底部双按钮
        DrawActionButton(b, font, _openButton, Game1.options.gamepadControls ? "[A] 打开掌中宝" : "打开掌中宝", _focusedButton == 0, AccentGreen);
        DrawActionButton(b, font, _closeButton, Game1.options.gamepadControls ? "[B] 稍后再看" : "收起 (ESC)", _focusedButton == 1, new Color(132, 102, 78));

        if (!Game1.options.hardwareCursor)
            this.drawMouse(b);
    }

    private static void DrawActionButton(SpriteBatch b, SpriteFont font, Rectangle rect, string label, bool focused, Color bg)
    {
        Color fill = focused ? bg : Color.Lerp(bg, Color.White, 0.28f);
        Color border = focused ? new Color(255, 232, 128) : new Color(82, 58, 42);
        TextWrapHelper.DrawPixelBorderBox(b, rect, fill, border, focused ? 3 : 2);
        Vector2 size = font.MeasureString(label);
        b.DrawString(font, label, new Vector2(rect.Center.X - size.X / 2f, rect.Center.Y - size.Y / 2f + 1), Color.White);
    }
}
