using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace PelicanPocket.UI;

/// <summary>
/// 左下角迷你炭灰像素手机图标（与展开后的炭灰金属像素手机 100% 缩放同源）。
/// </summary>
public sealed class CornerPhoneBadge
{
    public Rectangle Bounds { get; private set; }

    public void UpdateBounds()
    {
        int vh = Game1.uiViewport.Height;
        this.Bounds = new Rectangle(16, Math.Max(16, vh - 68), 40, 52);
    }

    public bool ContainsPoint(int x, int y) => this.Bounds.Contains(x, y);

    public void Draw(SpriteBatch b, bool hasSpecialAlert, PhoneTheme theme)
    {
        UpdateBounds();
        var rect = this.Bounds;
        bool hovered = rect.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));

        // 投影 + 右侧极小侧键凸起
        b.Draw(Game1.staminaRect, new Rectangle(rect.X + 3, rect.Y + 3, rect.Width, rect.Height), Color.Black * 0.25f);
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 1, rect.Y + 13, 3, 10), theme.ShellOutline);

        // 炭灰像素倒角机身
        Color body = hovered ? theme.ShellHighlight : theme.ShellBody;
        TextWrapHelper.DrawPixelRoundedRect(b, rect, body, hovered ? theme.SelectedBorder : theme.ShellOutline);

        // 顶部听筒 + 实时天气点
        b.Draw(Game1.staminaRect, new Rectangle(rect.Center.X - 6, rect.Y + 5, 12, 2), theme.ShellOutline);
        Color weatherDot = Game1.isGreenRain
            ? new Color(84, 214, 96)
            : (Game1.isRaining ? new Color(96, 174, 242) : new Color(248, 202, 76));
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 9, rect.Y + 5, 3, 3), weatherDot);

        // 内嵌浅米白小屏幕 + 顶栏深条
        var screenRect = new Rectangle(rect.X + 5, rect.Y + 10, rect.Width - 10, rect.Height - 22);
        b.Draw(Game1.staminaRect, screenRect, hovered ? Color.White : theme.ScreenBg);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X, screenRect.Y, screenRect.Width, 4), theme.StatusBarBg);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 8, screenRect.Width - 8, 2), theme.AccentGreen);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 14, screenRect.Width - 11, 2), theme.TextMuted);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 20, screenRect.Width - 9, 2), theme.TextMuted * 0.6f);

        // 底部 Home 键
        b.Draw(Game1.staminaRect, new Rectangle(rect.Center.X - 5, rect.Bottom - 9, 10, 4), hovered ? theme.SelectedBorder : new Color(72, 80, 96));

        // 特殊节点提醒：原版金色感叹号贴图
        if (hasSpecialAlert)
            TextWrapHelper.DrawAlertExclamation(b, rect.Right - 5, rect.Y - 4);

        // 鼠标悬停炭灰小气泡
        if (hovered)
        {
            string tip = "鹈鹕镇掌中宝 (F2 / 右摇杆 / LB+Y)";
            float scale = theme.Metrics.CaptionScale;
            var sz = TextWrapHelper.MeasureGameFont(Game1.smallFont, tip, scale);
            var tipRect = new Rectangle(rect.Right + 10, rect.Y + 10, (int)Math.Ceiling(sz.Width) + 20, (int)Math.Ceiling(sz.Height) + 12);
            TextWrapHelper.DrawPixelRoundedRect(b, tipRect, theme.StatusBarBg, theme.ShellOutline);

            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
            TextWrapHelper.DrawScaledText(b, Game1.smallFont, tip, new Vector2(tipRect.X + 10, tipRect.Y + 6), theme.StatusBarText, scale);
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        }
    }
}
