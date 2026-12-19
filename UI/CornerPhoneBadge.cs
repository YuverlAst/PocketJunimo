using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace PelicanPocket.UI;

/// <summary>
/// 位于屏幕左下角的极小复古木壳掌中宝图标（与展开后的木壳主界面视觉 100% 呼应）。
/// </summary>
public sealed class CornerPhoneBadge
{
    public Rectangle Bounds { get; private set; }

    public void UpdateBounds()
    {
        int vh = Game1.uiViewport.Height;
        this.Bounds = new Rectangle(16, Math.Max(16, vh - 66), 42, 50);
    }

    public bool ContainsPoint(int x, int y) => this.Bounds.Contains(x, y);

    public void Draw(SpriteBatch b, bool hasSpecialAlert, PhoneTheme theme)
    {
        UpdateBounds();
        var rect = this.Bounds;
        bool hovered = rect.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));

        // 1. 原版圆角暖木机身（与展开后的木壳掌中宝同色系）
        Color bodyTint = hovered ? new Color(255, 240, 206) : new Color(230, 198, 152);
        TextWrapHelper.DrawWoodButtonBox(b, rect, bodyTint, drawShadow: true);

        // 2. 顶部极细像素听筒 + 实时天气色点
        b.Draw(Game1.staminaRect, new Rectangle(rect.Center.X - 7, rect.Y + 6, 14, 2), new Color(92, 56, 30));
        Color weatherDot = Game1.isGreenRain
            ? new Color(84, 198, 92)
            : (Game1.isRaining ? new Color(92, 162, 224) : new Color(244, 194, 72));
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 10, rect.Y + 6, 3, 3), weatherDot);

        // 3. 暖羊皮纸小屏幕 + 两条极简文本线
        var screenRect = new Rectangle(rect.X + 7, rect.Y + 11, rect.Width - 14, rect.Height - 23);
        Color screenColor = hovered ? theme.CardSelectedBg : theme.ScreenBg;
        TextWrapHelper.DrawSoftCard(b, screenRect, screenColor, theme.TabBorder * 0.8f, 1);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 6, screenRect.Width - 8, 2), theme.AccentGreen);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 12, screenRect.Width - 11, 2), theme.TextMuted);
        b.Draw(Game1.staminaRect, new Rectangle(screenRect.X + 4, screenRect.Y + 18, screenRect.Width - 9, 2), theme.TextMuted * 0.65f);

        // 4. 底部小圆键（呼应展开界面底部正中 Home 键）
        b.Draw(Game1.staminaRect, new Rectangle(rect.Center.X - 4, rect.Bottom - 9, 8, 3), hovered ? theme.SelectedBorder : new Color(110, 70, 38));

        // 5. 有特殊节点提醒时，右上角绘制星露谷原版金色感叹号贴图
        if (hasSpecialAlert)
            TextWrapHelper.DrawAlertExclamation(b, rect.Right - 6, rect.Y - 4);

        // 6. 鼠标悬停提示气泡（原版圆角木牌 + 平滑清晰中文字体）
        if (hovered)
        {
            string tip = "鹈鹕镇掌中宝 (F2 / 右摇杆 / LB+Y)";
            float scale = theme.Metrics.CaptionScale;
            var sz = TextWrapHelper.MeasureGameFont(Game1.smallFont, tip, scale);
            var tipRect = new Rectangle(rect.Right + 8, rect.Y + 8, (int)Math.Ceiling(sz.Width) + 22, (int)Math.Ceiling(sz.Height) + 14);
            TextWrapHelper.DrawWoodButtonBox(b, tipRect, new Color(255, 245, 222), drawShadow: true);

            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
            TextWrapHelper.DrawScaledText(b, Game1.smallFont, tip, new Vector2(tipRect.X + 11, tipRect.Y + 7), theme.TextPrimary, scale);
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        }
    }
}
