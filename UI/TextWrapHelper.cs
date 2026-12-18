using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace PelicanPocket.UI;

/// <summary>
/// 中英混排按像素宽度精准换行与复古像素装饰绘制辅助。
/// </summary>
public static class TextWrapHelper
{
    public static List<string> WrapText(SpriteFont font, string text, int maxWidth)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text) || maxWidth <= 20)
            return lines;

        string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
        foreach (string para in paragraphs)
        {
            if (para.Length == 0)
            {
                lines.Add("");
                continue;
            }

            var current = new StringBuilder();
            foreach (char ch in para)
            {
                string candidate = current.ToString() + ch;
                if (current.Length > 0 && font.MeasureString(candidate).X > maxWidth)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    if (!char.IsWhiteSpace(ch))
                        current.Append(ch);
                }
                else
                {
                    current.Append(ch);
                }
            }

            if (current.Length > 0)
                lines.Add(current.ToString());
        }

        return lines;
    }

    public static void DrawPixelBorderBox(
        SpriteBatch b,
        Rectangle rect,
        Color fillColor,
        Color borderColor,
        int borderThickness = 2)
    {
        b.Draw(Game1.staminaRect, rect, fillColor);
        // 上
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, rect.Width, borderThickness), borderColor);
        // 下
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Bottom - borderThickness, rect.Width, borderThickness), borderColor);
        // 左
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, borderThickness, rect.Height), borderColor);
        // 右
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - borderThickness, rect.Y, borderThickness, rect.Height), borderColor);
    }

    public static void DrawTagPill(
        SpriteBatch b,
        SpriteFont font,
        string label,
        int x,
        int y,
        Color bgColor,
        Color textColor)
    {
        Vector2 size = font.MeasureString(label);
        var rect = new Rectangle(x, y, (int)Math.Ceiling(size.X) + 14, (int)Math.Ceiling(size.Y) + 4);
        b.Draw(Game1.staminaRect, rect, bgColor);
        b.DrawString(font, label, new Vector2(x + 7, y + 2), textColor);
    }

    public static int DrawWrappedLines(
        SpriteBatch b,
        SpriteFont font,
        IReadOnlyList<string> lines,
        int x,
        int y,
        Color color,
        int lineSpacing = 2)
    {
        int lineHeight = (int)Math.Ceiling(font.MeasureString("中").Y) + lineSpacing;
        int curY = y;
        foreach (string line in lines)
        {
            if (!string.IsNullOrEmpty(line))
                b.DrawString(font, line, new Vector2(x, curY), color);
            curY += lineHeight;
        }
        return curY;
    }
}
