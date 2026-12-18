using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace PelicanPocket.UI;

/// <summary>
/// 位于屏幕左下角的极小、克制像素手机唤醒徽章（仅方便键鼠随手点开，可在 GMCM 中关闭）。
/// </summary>
public sealed class CornerPhoneBadge
{
    public Rectangle Bounds { get; private set; }

    public void UpdateBounds()
    {
        int vh = Game1.uiViewport.Height;
        // 左下角留安全边距，避开底部物品栏、右下角体力条与右上角时钟
        this.Bounds = new Rectangle(16, Math.Max(16, vh - 68), 44, 52);
    }

    public bool ContainsPoint(int x, int y) => this.Bounds.Contains(x, y);

    public void Draw(SpriteBatch b, bool hasSpecialAlert)
    {
        UpdateBounds();
        var rect = this.Bounds;
        bool hovered = rect.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));

        Color shell = hovered ? new Color(82, 60, 44) : new Color(56, 42, 34);
        Color screen = hovered ? new Color(255, 245, 214) : new Color(242, 226, 192);
        Color border = hovered ? new Color(240, 200, 92) : new Color(34, 24, 18);

        TextWrapHelper.DrawPixelBorderBox(b, rect, shell, border, 2);
        // 顶部听筒
        b.Draw(Game1.staminaRect, new Rectangle(rect.X + 14, rect.Y + 5, 16, 2), new Color(138, 108, 86));
        // 小屏幕
        var screenRect = new Rectangle(rect.X + 6, rect.Y + 10, rect.Width - 12, rect.Height - 20);
        TextWrapHelper.DrawPixelBorderBox(b, screenRect, screen, new Color(128, 92, 60), 1);
        // 屏幕内两条小线条代表便签
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 7, screenRect.Width - 8, 2), new Color(92, 134, 84));
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 14, screenRect.Width - 12, 2), new Color(138, 104, 74));
        // 底部小圆键
        b.Draw(Game1.staminaRect, new Rectangle(rect.Center.X - 3, rect.Bottom - 7, 6, 3), new Color(172, 146, 118));

        // 有特殊节点提醒时右上角一颗极小琥珀色提示点
        if (hasSpecialAlert)
        {
            b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 8, rect.Y - 2, 10, 10), new Color(214, 76, 46));
        }

        if (hovered)
        {
            string tip = "鹈鹕镇掌中宝 (F2 / LB+Y)";
            Vector2 sz = Game1.smallFont.MeasureString(tip);
            var tipRect = new Rectangle(rect.Right + 8, rect.Y + 10, (int)sz.X + 16, (int)sz.Y + 8);
            TextWrapHelper.DrawPixelBorderBox(b, tipRect, new Color(52, 38, 28, 230), new Color(180, 140, 92), 2);
            b.DrawString(Game1.smallFont, tip, new Vector2(tipRect.X + 8, tipRect.Y + 4), Color.White);
        }
    }
}
