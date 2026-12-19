using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PelicanPocket.Core;
using StardewValley;
using StardewValley.Menus;

namespace PelicanPocket.UI;

public enum PocketTabIcon
{
    Today,
    Quests,
    Npcs,
    Advisor
}

/// <summary>
/// 星露谷原版像素木壳、圆角控件、原生小图标与缩放文字绘制组件库。
/// 保证左下角徽章、晨间简报与掌中宝主界面视觉高度统一。
/// </summary>
public static class TextWrapHelper
{
    // 星露谷原版 Game1.mouseCursors 贴图坐标
    private static readonly Rectangle WoodButtonNineSlice = new(432, 439, 9, 9);
    private static readonly Rectangle WoodBoxNineSlice = new(384, 396, 15, 15);
    private static readonly Rectangle ScrollTrackNineSlice = new(403, 383, 6, 6);
    private static readonly Rectangle ScrollThumbSrc = new(435, 463, 6, 10);
    private static readonly Rectangle CloseButtonSrc = new(337, 494, 12, 12);

    private static readonly Rectangle IconSunSrc = new(341, 421, 12, 8);
    private static readonly Rectangle IconQuestSrc = new(395, 497, 3, 8);
    private static readonly Rectangle IconHeartFullSrc = new(211, 428, 7, 6);
    private static readonly Rectangle IconHeartEmptySrc = new(218, 428, 7, 6);
    private static readonly Rectangle IconStarSrc = new(346, 392, 8, 8);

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
    /// 绘制统一的「复古木壳掌中宝」外壳：
    /// 原版手绘木纹九宫格 + 顶部像素听筒槽与天气状态点 + 底部像素小圆键（返回底部圆键热区供点击收起）。
    /// 请在 PointClamp 采样模式下调用以保持像素锐利。
    /// </summary>
    public static Rectangle DrawPocketShellFrame(
        SpriteBatch b,
        Rectangle bounds,
        DayContextSnapshot dayCtx,
        bool homeHovered)
    {
        // 1. 原版手绘木纹九宫格大外框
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

        // 2. 顶部正中复古像素听筒槽（呼应左下角小手机听筒）
        int speakerW = 54;
        int speakerX = bounds.Center.X - speakerW / 2;
        int speakerY = bounds.Y + 7;
        b.Draw(Game1.staminaRect, new Rectangle(speakerX, speakerY, speakerW, 4), new Color(86, 52, 28));
        b.Draw(Game1.staminaRect, new Rectangle(speakerX + 2, speakerY + 1, speakerW - 4, 2), new Color(54, 32, 18));
        b.Draw(Game1.staminaRect, new Rectangle(speakerX + 1, speakerY + 4, speakerW - 2, 1), new Color(224, 182, 124) * 0.7f);

        // 听筒右侧极简天气小指示灯
        Color ledColor = GetWeatherLedColor(dayCtx);
        var ledRect = new Rectangle(speakerX + speakerW + 8, speakerY, 6, 6);
        b.Draw(Game1.staminaRect, new Rectangle(ledRect.X - 1, ledRect.Y - 1, 8, 8), new Color(76, 46, 24));
        b.Draw(Game1.staminaRect, ledRect, ledColor);

        // 3. 底部正中像素小圆键（呼应左下角徽章底部圆键，点按可收起）
        var homeRect = new Rectangle(bounds.Center.X - 16, bounds.Bottom - 13, 32, 7);
        Color homeOuter = homeHovered ? new Color(214, 152, 52) : new Color(92, 56, 30);
        Color homeInner = homeHovered ? new Color(255, 232, 168) : new Color(188, 138, 82);
        b.Draw(Game1.staminaRect, new Rectangle(homeRect.X - 1, homeRect.Y - 1, homeRect.Width + 2, homeRect.Height + 2), homeOuter);
        b.Draw(Game1.staminaRect, homeRect, homeInner);
        b.Draw(Game1.staminaRect, new Rectangle(homeRect.X + 4, homeRect.Y + 2, homeRect.Width - 8, 2), new Color(246, 224, 178) * 0.8f);

        return new Rectangle(homeRect.X - 8, homeRect.Y - 5, homeRect.Width + 16, homeRect.Height + 10);
    }

    public static Color GetWeatherLedColor(DayContextSnapshot dayCtx)
    {
        if (dayCtx.IsGreenRainToday) return new Color(84, 198, 92);
        if (dayCtx.IsLightning) return new Color(216, 172, 62);
        if (dayCtx.IsRaining) return new Color(92, 162, 224);
        if (dayCtx.IsSnowing) return new Color(214, 236, 250);
        return new Color(244, 194, 72);
    }

    public static void DrawStardewCloseButton(SpriteBatch b, Rectangle bounds, bool hovered)
    {
        float drawScale = hovered ? 3.0f : 2.75f;
        var center = new Vector2(bounds.Center.X, bounds.Center.Y);
        b.Draw(
            Game1.mouseCursors,
            center,
            CloseButtonSrc,
            Color.White,
            0f,
            new Vector2(6, 6),
            drawScale,
            SpriteEffects.None,
            0.95f);
    }

    /// <summary>绘制星露谷原版圆角按钮九宫格（PointClamp 下调用）。</summary>
    public static void DrawWoodButtonBox(SpriteBatch b, Rectangle rect, Color tint, bool drawShadow = false)
    {
        IClickableMenu.drawTextureBox(
            b,
            Game1.mouseCursors,
            WoodButtonNineSlice,
            rect.X,
            rect.Y,
            rect.Width,
            rect.Height,
            tint,
            scale: 2f,
            drawShadow: drawShadow);
    }

    /// <summary>绘制星露谷原版圆角木质卡片框（PointClamp 下调用）。</summary>
    public static void DrawWoodCardBox(SpriteBatch b, Rectangle rect, Color tint)
    {
        IClickableMenu.drawTextureBox(
            b,
            Game1.mouseCursors,
            WoodBoxNineSlice,
            rect.X,
            rect.Y,
            rect.Width,
            rect.Height,
            tint,
            scale: 2f,
            drawShadow: false);
    }

    /// <summary>绘制 4 个标签页对应的星露谷原生像素小图标（PointClamp 下调用）。</summary>
    public static int DrawTabIcon(SpriteBatch b, PocketTabIcon icon, int x, int centerY, bool active)
    {
        var (src, scale) = icon switch
        {
            PocketTabIcon.Today => (IconSunSrc, 1.5f),
            PocketTabIcon.Quests => (IconQuestSrc, 2.0f),
            PocketTabIcon.Npcs => (IconHeartFullSrc, 2.0f),
            PocketTabIcon.Advisor => (IconStarSrc, 1.8f),
            _ => (IconStarSrc, 1.8f)
        };

        float drawW = src.Width * scale;
        float drawH = src.Height * scale;
        Color tint = active ? Color.White : Color.White * 0.82f;
        b.Draw(
            Game1.mouseCursors,
            new Vector2(x, centerY - drawH / 2f),
            src,
            tint,
            0f,
            Vector2.Zero,
            scale,
            SpriteEffects.None,
            0.93f);
        return (int)Math.Ceiling(drawW);
    }

    /// <summary>绘制左下角徽章右上角的原版金色感叹号提示贴图。</summary>
    public static void DrawAlertExclamation(SpriteBatch b, int x, int y)
    {
        b.Draw(
            Game1.mouseCursors,
            new Vector2(x, y),
            IconQuestSrc,
            Color.White,
            0f,
            Vector2.Zero,
            2.1f,
            SpriteEffects.None,
            0.95f);
    }

    /// <summary>绘制星露谷原版木质滚动条槽与滑块（PointClamp 下调用）。</summary>
    public static void DrawWoodScrollbar(SpriteBatch b, Rectangle trackRect, int scrollOffset, int maxScroll, int totalHeight, int viewportHeight)
    {
        if (maxScroll <= 0 || trackRect.Height <= 24)
            return;

        IClickableMenu.drawTextureBox(
            b,
            Game1.mouseCursors,
            ScrollTrackNineSlice,
            trackRect.X,
            trackRect.Y,
            trackRect.Width,
            trackRect.Height,
            Color.White * 0.85f,
            scale: 2f,
            drawShadow: false);

        int thumbH = Math.Max(22, trackRect.Height * viewportHeight / Math.Max(1, totalHeight));
        int usableH = Math.Max(1, trackRect.Height - thumbH - 4);
        int thumbY = trackRect.Y + 2 + (int)(usableH * (scrollOffset / (float)maxScroll));
        var thumbDest = new Rectangle(trackRect.X + 1, thumbY, Math.Max(8, trackRect.Width - 2), thumbH);
        b.Draw(Game1.mouseCursors, thumbDest, ScrollThumbSrc, Color.White);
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

        const float scale = 2f;
        const int stepX = 17;

        for (int i = 0; i < maxHearts; i++)
        {
            int hx = rowBounds.X + i * stepX;
            if (hx + 14 > rowBounds.Right + 2)
                break;

            var src = i < clamped ? IconHeartFullSrc : IconHeartEmptySrc;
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
