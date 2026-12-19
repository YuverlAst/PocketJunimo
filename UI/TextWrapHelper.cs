using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PelicanPocket.Core;
using StardewValley;

namespace PelicanPocket.UI;

public enum PocketTabIcon
{
    Today,
    Quests,
    Npcs,
    Advisor
}

public readonly record struct PhoneChassisLayout(
    Rectangle ScreenRect,
    Rectangle StatusBarRect,
    Rectangle HomeButtonRect);

/// <summary>
/// 16-bit 像素复古手机绘制组件库（炭灰金属机身 + 倒角圆角 + 侧边按键 + 额头听筒/天气灯 + 状态栏信号/体力电量 + 底部 Home 键）。
/// 保证左下角徽章、晨间锁屏通知与主界面 100% 视觉同源。
/// </summary>
public static class TextWrapHelper
{
    // 星露谷原生像素小图标（Game1.mouseCursors）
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
    /// 绘制带像素倒角圆角的矩形（16-bit 像素风核心，告别生硬直角）。
    /// </summary>
    public static void DrawPixelRoundedRect(SpriteBatch b, Rectangle r, Color fill, Color outline)
    {
        // 外描边（切去 4 个 4x4 角像素台阶）
        b.Draw(Game1.staminaRect, new Rectangle(r.X + 4, r.Y, r.Width - 8, r.Height), outline);
        b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y + 4, r.Width, r.Height - 8), outline);
        b.Draw(Game1.staminaRect, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), outline);

        // 内部主体（缩进 2px 描边）
        var inner = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        b.Draw(Game1.staminaRect, new Rectangle(inner.X + 2, inner.Y, inner.Width - 4, inner.Height), fill);
        b.Draw(Game1.staminaRect, new Rectangle(inner.X, inner.Y + 2, inner.Width, inner.Height - 4), fill);
    }

    /// <summary>
    /// 绘制完整 16-bit 炭灰金属复古像素手机外壳，并返回内嵌屏幕区、状态栏区与底部 Home 键热区。
    /// 请在 PointClamp 模式下调用。
    /// </summary>
    public static PhoneChassisLayout DrawPixelPhoneChassis(
        SpriteBatch b,
        Rectangle outer,
        DayContextSnapshot dayCtx,
        PhoneTheme theme,
        bool homeHovered)
    {
        // 1. 柔和像素投影
        var shadow = new Rectangle(outer.X + 5, outer.Y + 6, outer.Width, outer.Height);
        b.Draw(Game1.staminaRect, new Rectangle(shadow.X + 4, shadow.Y, shadow.Width - 8, shadow.Height), Color.Black * 0.28f);
        b.Draw(Game1.staminaRect, new Rectangle(shadow.X, shadow.Y + 4, shadow.Width, shadow.Height - 8), Color.Black * 0.28f);

        // 2. 右侧物理按键凸起（电源键 + 音量键，一眼认出是手机！）
        b.Draw(Game1.staminaRect, new Rectangle(outer.Right - 1, outer.Y + 54, 4, 24), theme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(outer.Right, outer.Y + 56, 2, 20), theme.ShellHighlight);
        b.Draw(Game1.staminaRect, new Rectangle(outer.Right - 1, outer.Y + 90, 4, 42), theme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(outer.Right, outer.Y + 92, 2, 38), theme.ShellHighlight);

        // 3. 像素倒角圆角机身主体
        DrawPixelRoundedRect(b, outer, theme.ShellBody, theme.ShellOutline);

        // 左上边缘 2px 金属微高光，增强立体机身质感
        b.Draw(Game1.staminaRect, new Rectangle(outer.X + 6, outer.Y + 2, outer.Width - 12, 2), theme.ShellHighlight);
        b.Draw(Game1.staminaRect, new Rectangle(outer.X + 2, outer.Y + 6, 2, outer.Height - 12), theme.ShellHighlight * 0.75f);

        // 4. 宽敞额头区（顶部 26px）：像素听筒槽 + 前置小镜头 + 实时天气指示灯
        int speakerW = 56;
        int speakerX = outer.Center.X - speakerW / 2;
        int speakerY = outer.Y + 11;
        b.Draw(Game1.staminaRect, new Rectangle(speakerX, speakerY, speakerW, 5), theme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(speakerX + 2, speakerY + 1, speakerW - 4, 3), new Color(18, 20, 26));
        b.Draw(Game1.staminaRect, new Rectangle(speakerX + 1, speakerY + 5, speakerW - 2, 1), theme.ShellHighlight * 0.65f);

        // 听筒左侧前置镜头像素点
        b.Draw(Game1.staminaRect, new Rectangle(speakerX - 18, speakerY - 1, 7, 7), theme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(speakerX - 16, speakerY + 1, 3, 3), new Color(68, 96, 134));

        // 听筒右侧实时天气指示小灯
        Color weatherLed = GetWeatherLedColor(dayCtx);
        b.Draw(Game1.staminaRect, new Rectangle(speakerX + speakerW + 12, speakerY, 6, 6), theme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(speakerX + speakerW + 13, speakerY + 1, 4, 4), weatherLed);

        // 5. 内嵌屏幕凹槽 + 浅米白屏幕底色
        var screenRect = new Rectangle(outer.X + 12, outer.Y + 26, outer.Width - 24, outer.Height - 58);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X - 2, screenRect.Y - 2, screenRect.Width + 4, screenRect.Height + 4), theme.ScreenBezel);
        b.Draw(Game1.staminaRect, screenRect, theme.ScreenBg);

        // 6. 屏幕顶部深色手机状态栏（32px 高，给关闭按钮留足好点空间）
        var statusBarRect = new Rectangle(screenRect.X, screenRect.Y, screenRect.Width, 32);
        b.Draw(Game1.staminaRect, statusBarRect, theme.StatusBarBg);

        // 状态栏右侧像素信号格（3 格）+ 实时体力电量小电池（为右侧 28x28 关闭按钮留足间距）
        int batteryX = statusBarRect.Right - 66;
        int batteryY = statusBarRect.Y + 11;
        DrawPixelSignalAndBattery(b, batteryX - 20, batteryY, dayCtx);

        // 7. 底部宽敞下巴（32px 高）：居中精致大号 Home 键（更好点）
        var homeVisual = new Rectangle(outer.Center.X - 28, outer.Bottom - 23, 56, 14);
        Color homeFill = homeHovered ? theme.SelectedBorder : Color.Lerp(theme.ShellBody, theme.ShellHighlight, 0.45f);
        DrawPixelRoundedRect(b, homeVisual, homeFill, theme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(homeVisual.X + 8, homeVisual.Y + 5, homeVisual.Width - 16, 2), Color.White * (homeHovered ? 0.90f : 0.50f));

        var homeHit = new Rectangle(homeVisual.X - 12, homeVisual.Y - 6, homeVisual.Width + 24, homeVisual.Height + 12);
        return new PhoneChassisLayout(screenRect, statusBarRect, homeHit);
    }

    private static void DrawPixelSignalAndBattery(SpriteBatch b, int signalX, int y, DayContextSnapshot dayCtx)
    {
        // 3 格像素信号条
        Color sigColor = new(184, 196, 214);
        b.Draw(Game1.staminaRect, new Rectangle(signalX, y + 6, 3, 4), sigColor);
        b.Draw(Game1.staminaRect, new Rectangle(signalX + 5, y + 3, 3, 7), sigColor);
        b.Draw(Game1.staminaRect, new Rectangle(signalX + 10, y, 3, 10), sigColor);

        // 像素小电池（按当前体力百分比实时填充！）
        int bx = signalX + 19;
        b.Draw(Game1.staminaRect, new Rectangle(bx, y, 22, 10), new Color(184, 196, 214));
        b.Draw(Game1.staminaRect, new Rectangle(bx + 2, y + 2, 18, 6), new Color(28, 32, 40));
        b.Draw(Game1.staminaRect, new Rectangle(bx + 22, y + 3, 2, 4), new Color(184, 196, 214));

        float ratio = dayCtx.MaxStamina > 0 ? Math.Clamp(dayCtx.Stamina / (float)dayCtx.MaxStamina, 0f, 1f) : 1f;
        int fillW = (int)Math.Round(16 * ratio);
        Color chargeColor = ratio > 0.45f
            ? new Color(84, 196, 108)
            : (ratio > 0.20f ? new Color(236, 182, 58) : new Color(224, 82, 68));
        if (fillW > 0)
            b.Draw(Game1.staminaRect, new Rectangle(bx + 3, y + 3, fillW, 4), chargeColor);
    }

    public static Color GetWeatherLedColor(DayContextSnapshot dayCtx)
    {
        if (dayCtx.IsGreenRainToday) return new Color(84, 214, 96);
        if (dayCtx.IsLightning) return new Color(238, 192, 62);
        if (dayCtx.IsRaining) return new Color(96, 174, 242);
        if (dayCtx.IsSnowing) return new Color(214, 238, 255);
        return new Color(248, 202, 76);
    }

    public static void DrawStatusCloseIcon(SpriteBatch b, Rectangle rect, bool hovered)
    {
        Color bg = hovered ? new Color(204, 68, 54) : new Color(64, 72, 88);
        DrawSoftCard(b, rect, bg, hovered ? new Color(248, 166, 152) : new Color(96, 106, 124), 1);
        // 放大清晰像素 X 符号
        Color xCol = Color.White;
        int cx = rect.Center.X;
        int cy = rect.Center.Y;
        for (int d = -6; d <= 6; d++)
        {
            b.Draw(Game1.staminaRect, new Rectangle(cx + d - 1, cy + d - 1, 2, 2), xCol);
            b.Draw(Game1.staminaRect, new Rectangle(cx + d - 1, cy - d - 1, 2, 2), xCol);
        }
    }

    public static int DrawTabIcon(SpriteBatch b, PocketTabIcon icon, int x, int centerY, bool active)
    {
        var (src, scale) = icon switch
        {
            PocketTabIcon.Today => (IconSunSrc, 1.45f),
            PocketTabIcon.Quests => (IconQuestSrc, 1.9f),
            PocketTabIcon.Npcs => (IconHeartFullSrc, 1.9f),
            PocketTabIcon.Advisor => (IconStarSrc, 1.75f),
            _ => (IconStarSrc, 1.75f)
        };

        float drawW = src.Width * scale;
        float drawH = src.Height * scale;
        Color tint = active ? Color.White : Color.White * 0.72f;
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

    public static void DrawSoftCard(
        SpriteBatch b,
        Rectangle rect,
        Color fillColor,
        Color? borderColor,
        int borderThickness = 1)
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
