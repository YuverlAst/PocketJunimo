using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace PelicanPocket.UI;

/// <summary>
/// 星露谷原版像素木纹框与缩放文字渲染辅助。
/// </summary>
public static class TextWrapHelper
{
    public static TextBoxMetrics MeasureGameFont(SpriteFont font, string text, float scale)
    {
        if (string.IsNullOrEmpty(text))
            return new TextBoxMetrics(0f, font.MeasureString("中").Y * scale);
        Vector2 sz = font.MeasureString(text) * scale;
        return new TextBoxMetrics(sz.X, sz.Y);
    }

    public static void DrawScaledText(
        SpriteBatch b,
        SpriteFont font,
        string text,
        Vector2 position,
        Color color,
        float scale)
    {
        if (string.IsNullOrEmpty(text))
            return;
        b.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.9f);
    }

    /// <summary>
    /// 使用星露谷原版手绘木纹九宫格贴图绘制主容器外壳（融入原版美术，告别简陋黑框）。
    /// </summary>
    public static void DrawStardewWoodFrame(SpriteBatch b, Rectangle bounds)
    {
        IClickableMenu.drawTextureBox(
            b,
            Game1.menuTexture,
            new Rectangle(0, 256, 60, 60),
            bounds.X,
            bounds.Y,
            bounds.Width,
            bounds.Height,
            Color.White,
            scale: 1f,
            drawShadow: true);
    }

    /// <summary>
    /// 使用星露谷原版自带的像素叉号按钮贴图。
    /// </summary>
    public static void DrawStardewCloseButton(SpriteBatch b, Rectangle bounds, bool hovered)
    {
        float drawScale = hovered ? 3.2f : 3.0f;
        var src = new Rectangle(337, 494, 12, 12);
        var center = new Vector2(bounds.Center.X, bounds.Center.Y);
        b.Draw(
            Game1.mouseCursors,
            center,
            src,
            Color.White,
            0f,
            new Vector2(6, 6),
            drawScale,
            SpriteEffects.None,
            0.95f);
    }

    public static void DrawSoftCard(
        SpriteBatch b,
        Rectangle rect,
        Color fillColor,
        Color? borderColor,
        int borderThickness = 2)
    {
        b.Draw(Game1.staminaRect, rect, fillColor);
        if (borderColor.HasValue)
        {
            Color c = borderColor.Value;
            b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, rect.Width, borderThickness), c);
            b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Bottom - borderThickness, rect.Width, borderThickness), c);
            b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, borderThickness, rect.Height), c);
            b.Draw(Game1.staminaRect, new Rectangle(rect.Right - borderThickness, rect.Y, borderThickness, rect.Height), c);
        }
    }

    public static void DrawLaidOutBlock(
        SpriteBatch b,
        SpriteFont font,
        LaidOutTextBlock block,
        Color color)
    {
        int curY = block.Bounds.Y;
        foreach (string line in block.Lines)
        {
            if (!string.IsNullOrEmpty(line))
                DrawScaledText(b, font, line, new Vector2(block.Bounds.X, curY), color, block.Scale);
            curY += block.LineHeight;
        }
    }

    public static Rectangle ToXnaRect(LayoutRect r) => new(r.X, r.Y, r.Width, r.Height);

    /// <summary>
    /// 使用星露谷原版 SocialPage 像素小红心贴图绘制好感度（实心红心 + 空心灰心）。
    /// </summary>
    public static void DrawFriendshipHearts(SpriteBatch b, Rectangle rowBounds, int filledHearts)
    {
        int clamped = Math.Max(0, filledHearts);
        int maxHearts = clamped > 10 ? 14 : 10;
        var fullHeartSrc = new Rectangle(211, 428, 7, 6);
        var emptyHeartSrc = new Rectangle(218, 428, 7, 6);

        const float scale = 2f; // 7x6 -> 14x12 像素，清晰锐利
        const int stepX = 17;   // 14px + 3px 间距

        for (int i = 0; i < maxHearts; i++)
        {
            int hx = rowBounds.X + i * stepX;
            if (hx + 14 > rowBounds.Right + 2)
                break;

            var src = i < clamped ? fullHeartSrc : emptyHeartSrc;
            b.Draw(
                Game1.mouseCursors,
                new Vector2(hx, rowBounds.Y),
                src,
                Color.White,
                0f,
                Vector2.Zero,
                scale,
                SpriteEffects.None,
                0.92f);
        }
    }
}
