using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace PelicanPocket.UI;

/// <summary>
/// 位于屏幕左下角的极小复古像素小手机图标（仅键鼠友好，可在 GMCM 中关闭）。
/// </summary>
public sealed class CornerPhoneBadge
{
    public Rectangle Bounds { get; private set; }

    public void UpdateBounds()
    {
        int vh = Game1.uiViewport.Height;
        this.Bounds = new Rectangle(16, Math.Max(16, vh - 64), 40, 48);
    }

    public bool ContainsPoint(int x, int y) => this.Bounds.Contains(x, y);

    public void Draw(SpriteBatch b, bool hasSpecialAlert, PhoneTheme theme)
    {
        UpdateBounds();
        var rect = this.Bounds;
        bool hovered = rect.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));

        Color shell = hovered ? new Color(118, 82, 52) : new Color(92, 64, 42);
        Color screen = hovered ? theme.CardSelectedBg : theme.ScreenBg;
        Color border = hovered ? theme.SelectedBorder : new Color(56, 36, 22);

        TextWrapHelper.DrawSoftCard(b, rect, shell, border, 2);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X + 12, rect.Y + 4, 16, 2), new Color(172, 138, 102));

        var screenRect = new Rectangle(rect.X + 5, rect.Y + 9, rect.Width - 10, rect.Height - 18);
        TextWrapHelper.DrawSoftCard(b, screenRect, screen, theme.TabBorder, 1);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 6, screenRect.Width - 8, 2), theme.AccentGreen);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 13, screenRect.Width - 11, 2), theme.TextMuted);
        b.Draw(Game1.staminaRect, new Rectangle(rect.Center.X - 3, rect.Bottom - 6, 6, 3), new Color(196, 164, 126));

        if (hasSpecialAlert)
            b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 7, rect.Y - 2, 9, 9), theme.AccentAlert);

        if (hovered)
        {
            string tip = "鹈鹕镇掌中宝 (F2 / 右摇杆按下 / LB+Y)";
            float scale = theme.Metrics.CaptionScale;
            var sz = TextWrapHelper.MeasureGameFont(Game1.smallFont, tip, scale);
            var tipRect = new Rectangle(rect.Right + 8, rect.Y + 8, (int)Math.Ceiling(sz.Width) + 16, (int)Math.Ceiling(sz.Height) + 10);
            TextWrapHelper.DrawSoftCard(b, tipRect, new Color(56, 38, 26, 232), theme.SelectedBorder, 2);
            TextWrapHelper.DrawScaledText(b, Game1.smallFont, tip, new Vector2(tipRect.X + 8, tipRect.Y + 5), Color.White, scale);
        }
    }
}
