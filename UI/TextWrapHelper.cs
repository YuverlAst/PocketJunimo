using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PocketJunimo.Core;
using StardewValley;
using StardewValley.Menus;

namespace PocketJunimo.UI;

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
    // 星露谷原生像素小图标（Game1.mouseCursors / Game1.menuTexture）
    private static readonly Rectangle IconSunSrc = new(341, 421, 12, 8);
    private static readonly Rectangle IconRainSrc = new(365, 421, 12, 8);
    private static readonly Rectangle IconStormSrc = new(377, 421, 12, 8);
    private static readonly Rectangle IconSnowSrc = new(389, 421, 12, 8);
    private static readonly Rectangle IconQuestSrc = new(395, 497, 3, 8);
    private static readonly Rectangle IconHeartFullSrc = new(211, 428, 7, 6);
    private static readonly Rectangle IconHeartEmptySrc = new(218, 428, 7, 6);
    private static readonly Rectangle IconStarSrc = new(346, 392, 8, 8);
    private static readonly Rectangle NativeCloseBtnSrc = new(337, 494, 12, 12);
    private static readonly Rectangle NativeWoodBoxSrc = new(0, 256, 60, 60);
    private static readonly Rectangle NativeQuestCardSrc = new(384, 396, 15, 15);
    private static readonly Rectangle NativeInventorySlotSrc = new(128, 128, 64, 64);
    private static readonly Rectangle NativeScrollTrackSrc = new(403, 383, 6, 6);
    private static readonly Rectangle NativeScrollThumbSrc = new(435, 463, 6, 10);
    private static readonly Rectangle SilverStarSrc = new(338, 400, 8, 8);
    private static readonly Rectangle GoldStarSrc = new(346, 400, 8, 8);
    private static readonly Rectangle IridiumStarSrc = new(346, 392, 8, 8);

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

    /// <summary>
    /// 使用星露谷原版背包/菜单 9-slice 木框纹理（Game1.menuTexture）绘制主面板，自动兼容所有 UI 美化 Mod。
    /// 请在 PointClamp 模式下调用。
    /// </summary>
    public static void DrawNativeWoodPanel(SpriteBatch b, Rectangle outer, bool drawShadow = true)
    {
        IClickableMenu.drawTextureBox(
            b,
            Game1.menuTexture,
            NativeWoodBoxSrc,
            outer.X,
            outer.Y,
            outer.Width,
            outer.Height,
            Color.White,
            scale: 1f,
            drawShadow: drawShadow);
    }

    /// <summary>
    /// 绘制顶部凸出的星露谷原版木质页签（未选中略暗并略微上收，选中态底部严格落在主木框顶边内，绝不压到正文）。
    /// 请在 PointClamp 模式下调用。
    /// </summary>
    public static void DrawNativeWoodTab(SpriteBatch b, Rectangle tabRect, bool active)
    {
        int yOffset = active ? 0 : 4;
        int drawH = active ? tabRect.Height + 6 : tabRect.Height + 4;
        Color tint = active ? Color.White : new Color(212, 194, 170);
        IClickableMenu.drawTextureBox(
            b,
            Game1.menuTexture,
            NativeWoodBoxSrc,
            tabRect.X,
            tabRect.Y + yOffset,
            tabRect.Width,
            drawH,
            tint,
            scale: 0.65f,
            drawShadow: false);
    }

    /// <summary>
    /// 绘制星露谷原生右上角红色像素 X 关闭按钮（Game1.mouseCursors）。
    /// </summary>
    public static void DrawNativeCloseButton(SpriteBatch b, Rectangle rect, bool hovered)
    {
        float baseScale = Math.Min(rect.Width, rect.Height) / 12f;
        float scale = hovered ? baseScale * 1.08f : baseScale;
        float drawSize = 12f * scale;
        var pos = new Vector2(rect.Center.X - drawSize / 2f, rect.Center.Y - drawSize / 2f);
        b.Draw(
            Game1.mouseCursors,
            pos,
            NativeCloseBtnSrc,
            Color.White,
            0f,
            Vector2.Zero,
            scale,
            SpriteEffects.None,
            0.96f);
    }

    /// <summary>
    /// 使用星露谷原版 QuestLog / ShopMenu 内嵌 9-slice 羊皮纸卡片贴图绘制（自带倒角像素边框，自动适配所有 UI 美化 Mod）。
    /// </summary>
    public static void DrawNativeSlotCard(SpriteBatch b, Rectangle rect, Color fillColor, Color borderColor, bool selected)
    {
        Color tint = selected ? Color.White : new Color(244, 232, 212);
        IClickableMenu.drawTextureBox(
            b,
            Game1.mouseCursors,
            NativeQuestCardSrc,
            rect.X,
            rect.Y,
            rect.Width,
            rect.Height,
            tint,
            scale: 3f,
            drawShadow: false);

        if (selected && rect.Width > 12 && rect.Height > 12)
        {
            // 选中态加一层柔和金棕内描边，焦点清晰不刺眼
            DrawSoftCard(b, new Rectangle(rect.X + 3, rect.Y + 3, rect.Width - 6, rect.Height - 6), Color.Transparent, borderColor * 0.75f, 2);
        }
    }

    /// <summary>
    /// 绘制星露谷原版 NPC 像素头像框（直接读取 npc.Portrait 64x64 头部贴图，兼容原版及 SVE 等所有拓展 NPC）。
    /// </summary>
    public static void DrawNpcPortrait(SpriteBatch b, Rectangle bounds, string npcInternalName)
    {
        // 原版背包槽/木框底座
        b.Draw(Game1.menuTexture, bounds, NativeInventorySlotSrc, Color.White);
        try
        {
            var npc = Game1.getCharacterFromName(npcInternalName);
            var portrait = npc?.Portrait;
            if (portrait is not null)
            {
                var dest = new Rectangle(bounds.X + 4, bounds.Y + 4, Math.Max(8, bounds.Width - 8), Math.Max(8, bounds.Height - 8));
                b.Draw(portrait, dest, new Rectangle(0, 0, Math.Min(64, portrait.Width), Math.Min(64, portrait.Height)), Color.White);
            }
        }
        catch
        {
            // 忽略异常头像
        }
    }

    /// <summary>
    /// 绘制星露谷原版背包同款物品图标槽（含真实 16x16 物品贴图与银/金/铱品质星标）。
    /// </summary>
    public static void DrawInventoryItemSlot(SpriteBatch b, Rectangle bounds, string bareItemId, int quality)
    {
        b.Draw(Game1.menuTexture, bounds, NativeInventorySlotSrc, Color.White);
        try
        {
            var data = ItemRegistry.GetDataOrErrorItem($"(O){bareItemId}");
            var tex = data?.GetTexture();
            if (tex is not null)
            {
                var src = data!.GetSourceRect();
                int pad = Math.Max(4, bounds.Width / 7);
                var dest = new Rectangle(bounds.X + pad, bounds.Y + pad, bounds.Width - pad * 2, bounds.Height - pad * 2);
                b.Draw(tex, dest, src, Color.White);
            }

            if (quality > 0)
            {
                Rectangle starSrc = quality switch
                {
                    1 => SilverStarSrc,
                    2 => GoldStarSrc,
                    _ => IridiumStarSrc
                };
                b.Draw(Game1.mouseCursors, new Vector2(bounds.X + 3, bounds.Bottom - 14), starSrc, Color.White, 0f, Vector2.Zero, 1.4f, SpriteEffects.None, 0.96f);
            }
        }
        catch
        {
            // 忽略无效物品 ID
        }
    }

    /// <summary>
    /// 在「今日」概览条左侧绘制原版像素天气图标，返回占用的水平宽度。
    /// </summary>
    public static int DrawWeatherIcon(SpriteBatch b, int x, int centerY, DayContextSnapshot dayCtx)
    {
        Rectangle src = IconSunSrc;
        Color tint = Color.White;
        if (dayCtx.IsGreenRainToday)
        {
            src = IconRainSrc;
            tint = new Color(130, 232, 145);
        }
        else if (dayCtx.IsLightning)
        {
            src = IconStormSrc;
        }
        else if (dayCtx.IsRaining)
        {
            src = IconRainSrc;
        }
        else if (dayCtx.IsSnowing)
        {
            src = IconSnowSrc;
        }

        const float scale = 1.9f;
        float drawW = src.Width * scale;
        float drawH = src.Height * scale;
        b.Draw(Game1.mouseCursors, new Vector2(x, centerY - drawH / 2f), src, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.94f);
        return (int)Math.Ceiling(drawW);
    }

    /// <summary>
    /// 绘制星露谷原版木质滚动条（与 SocialPage / OptionsPage 完全同款：9-slice 凹槽轨道 + 等比例无拉伸木质滑块）。
    /// </summary>
    public static void DrawNativeWoodenScrollbar(SpriteBatch b, int trackX, int trackY, int trackH, float scrollRatio)
    {
        const int trackW = 18;
        const int thumbW = 18;
        const int thumbH = 30; // 6x10 原版滑块按 3x 等比缩放，绝不拉长变形
        int safeTrackH = Math.Max(thumbH + 8, trackH);

        IClickableMenu.drawTextureBox(
            b,
            Game1.mouseCursors,
            NativeScrollTrackSrc,
            trackX,
            trackY,
            trackW,
            safeTrackH,
            Color.White,
            scale: 3f,
            drawShadow: false);

        float clamped = Math.Clamp(scrollRatio, 0f, 1f);
        int travel = Math.Max(0, safeTrackH - thumbH - 4);
        int thumbY = trackY + 2 + (int)Math.Round(travel * clamped);

        b.Draw(
            Game1.mouseCursors,
            new Rectangle(trackX, thumbY, thumbW, thumbH),
            NativeScrollThumbSrc,
            Color.White);
    }

    /// <summary>
    /// 在 GMCM 设置页中实时绘制当前所选「外观主题 + 面板布局/停靠位置」的迷你游戏屏幕预览（224x132）。
    /// </summary>
    public static void DrawThemeMiniPreview(SpriteBatch b, Vector2 pos, string? presetName, string? panelDock = "center")
    {
        var previewTheme = new PhoneTheme();
        previewTheme.ApplyUserOverrides(presetName ?? "NativeWood", panelDock ?? "center", "Standard", 460);

        int bx = (int)pos.X;
        int by = (int)pos.Y + 4;
        const int screenW = 224;
        const int screenH = 128;

        // 1. 迷你游戏屏幕底框（柔和星露谷草地绿 + 右上角时钟/底部工具栏微示意，一眼看出居中/靠左/靠右效果）
        var screenFrame = new Rectangle(bx, by, screenW, screenH);
        DrawSoftCard(b, screenFrame, new Color(96, 140, 74), new Color(56, 84, 44), 2);
        // 迷你右上角时钟占位
        b.Draw(Game1.staminaRect, new Rectangle(screenFrame.Right - 32, screenFrame.Y + 6, 26, 14), new Color(214, 168, 102) * 0.65f);
        // 迷你底部背包栏占位
        b.Draw(Game1.staminaRect, new Rectangle(screenFrame.Center.X - 44, screenFrame.Bottom - 12, 88, 7), new Color(172, 120, 68) * 0.65f);

        // 2. 根据布局模式（center 居中宽手账 / left 左侧紧凑 / right 右侧紧凑）计算迷你面板位置与宽高
        string dock = (panelDock ?? "center").Trim().ToLowerInvariant();
        bool isCenter = dock == "center";
        int w = isCenter ? 132 : 84;
        int h = isCenter ? 104 : 108;
        int x = dock switch
        {
            "left" => screenFrame.X + 8,
            "right" => screenFrame.Right - w - 8,
            _ => screenFrame.Center.X - w / 2
        };
        int y = screenFrame.Center.Y - h / 2 - (isCenter ? 2 : 0);

        if (previewTheme.IsNativeWoodStyle)
        {
            const int tabH = 16;
            var panelRect = new Rectangle(x, y + tabH - 4, w, h - (tabH - 4));
            int tabW = isCenter ? 22 : 15;
            for (int i = 1; i < 4; i++)
                DrawNativeWoodTab(b, new Rectangle(x + 8 + i * (tabW + 2), y, tabW, tabH), active: false);
            DrawNativeWoodPanel(b, panelRect, drawShadow: false);
            DrawNativeWoodTab(b, new Rectangle(x + 8, y, tabW, tabH), active: true);
            DrawNativeCloseButton(b, new Rectangle(panelRect.Right - 16, y + 1, 15, 15), hovered: false);

            int ix = panelRect.X + 10;
            int iw = Math.Max(20, panelRect.Width - 20);
            b.Draw(Game1.staminaRect, new Rectangle(ix, panelRect.Y + 14, Math.Min(46, iw), 3), previewTheme.StatusBarText * 0.85f);
            b.Draw(Game1.staminaRect, new Rectangle(ix, panelRect.Y + 20, iw, 1), previewTheme.CardDivider * 0.75f);

            var card1 = new Rectangle(ix, panelRect.Y + 24, iw, 26);
            DrawNativeSlotCard(b, card1, previewTheme.CardSelectedBg, previewTheme.SelectedBorder, selected: true);
            b.Draw(Game1.staminaRect, new Rectangle(card1.X + 6, card1.Y + 7, Math.Min(48, iw - 12), 3), previewTheme.TextTitle);
            b.Draw(Game1.staminaRect, new Rectangle(card1.X + 6, card1.Y + 14, Math.Max(10, iw - 16), 2), previewTheme.TextPrimary * 0.75f);

            var card2 = new Rectangle(ix, card1.Bottom + 4, iw, 24);
            DrawNativeSlotCard(b, card2, previewTheme.CardBg, previewTheme.CardBorder, selected: false);
            b.Draw(Game1.staminaRect, new Rectangle(card2.X + 6, card2.Y + 7, Math.Min(38, iw - 12), 3), previewTheme.TextTitle);
            b.Draw(Game1.staminaRect, new Rectangle(card2.X + 6, card2.Y + 14, Math.Max(10, iw - 20), 2), previewTheme.TextPrimary * 0.75f);
            return;
        }

        // 手机风迷你预览
        var outer = new Rectangle(x, y, w, h);
        DrawPixelRoundedRect(b, outer, previewTheme.ShellBody, previewTheme.ShellOutline);
        b.Draw(Game1.staminaRect, new Rectangle(outer.Center.X - 10, outer.Y + 3, 20, 2), previewTheme.ShellOutline);

        var screen = new Rectangle(outer.X + 5, outer.Y + 9, outer.Width - 10, outer.Height - 20);
        b.Draw(Game1.staminaRect, new Rectangle(screen.X - 1, screen.Y - 1, screen.Width + 2, screen.Height + 2), previewTheme.ScreenBezel);
        b.Draw(Game1.staminaRect, screen, previewTheme.ScreenBg);

        var status = new Rectangle(screen.X, screen.Y, screen.Width, 11);
        b.Draw(Game1.staminaRect, status, previewTheme.StatusBarBg);
        b.Draw(Game1.staminaRect, new Rectangle(status.X + 4, status.Y + 4, Math.Min(28, status.Width - 18), 3), previewTheme.StatusBarText * 0.9f);
        b.Draw(Game1.staminaRect, new Rectangle(status.Right - 11, status.Y + 3, 7, 4), new Color(84, 196, 108));

        int cx = screen.X + 4;
        int cw = Math.Max(16, screen.Width - 8);
        var pCard1 = new Rectangle(cx, status.Bottom + 4, cw, 23);
        DrawSoftCard(b, pCard1, previewTheme.CardSelectedBg, previewTheme.SelectedBorder, 1);
        b.Draw(Game1.staminaRect, new Rectangle(pCard1.X + 1, pCard1.Y + 1, 2, pCard1.Height - 2), previewTheme.AccentGreen);
        b.Draw(Game1.staminaRect, new Rectangle(pCard1.X + 5, pCard1.Y + 5, Math.Min(36, cw - 10), 3), previewTheme.AccentGreen);
        b.Draw(Game1.staminaRect, new Rectangle(pCard1.X + 5, pCard1.Y + 12, Math.Max(8, cw - 12), 2), previewTheme.TextPrimary * 0.7f);

        var pCard2 = new Rectangle(cx, pCard1.Bottom + 4, cw, 22);
        DrawSoftCard(b, pCard2, previewTheme.CardBg, previewTheme.CardBorder, 1);
        b.Draw(Game1.staminaRect, new Rectangle(pCard2.X + 1, pCard2.Y + 1, 2, pCard2.Height - 2), previewTheme.AccentBlue);
        b.Draw(Game1.staminaRect, new Rectangle(pCard2.X + 5, pCard2.Y + 5, Math.Min(30, cw - 10), 3), previewTheme.AccentBlue);
        b.Draw(Game1.staminaRect, new Rectangle(pCard2.X + 5, pCard2.Y + 12, Math.Max(8, cw - 14), 2), previewTheme.TextPrimary * 0.7f);

        var tabs = new Rectangle(screen.X, screen.Bottom - 11, screen.Width, 11);
        b.Draw(Game1.staminaRect, tabs, previewTheme.TabBarBg);
        b.Draw(Game1.staminaRect, new Rectangle(tabs.X, tabs.Y, tabs.Width / 4, tabs.Height), previewTheme.TabActiveBg);
        b.Draw(Game1.staminaRect, new Rectangle(tabs.X, tabs.Y, tabs.Width / 4, 2), previewTheme.AccentGreen);

        var home = new Rectangle(outer.Center.X - 10, outer.Bottom - 8, 20, 5);
        DrawPixelRoundedRect(b, home, Color.Lerp(previewTheme.ShellBody, previewTheme.ShellHighlight, 0.45f), previewTheme.ShellOutline);
    }

    public static void DrawLaidOutBlock(
        SpriteBatch b,
        SpriteFont font,
        LaidOutTextBlock block,
        Color color,
        int offsetX = 0,
        int offsetY = 0)
    {
        int curY = offsetY + block.Bounds.Y;
        int x = offsetX + block.Bounds.X;
        foreach (string line in block.Lines)
        {
            if (!string.IsNullOrEmpty(line))
                DrawScaledText(b, font, line, new Vector2(x, curY), color, block.Scale);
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
