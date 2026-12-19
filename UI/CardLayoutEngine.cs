using System.Text;

namespace PocketJunimo.UI;

public readonly record struct TextBoxMetrics(float Width, float Height);

public readonly record struct LayoutRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

public sealed class TextBlockSpec
{
    public string Text { get; init; } = "";
    public float Scale { get; init; } = 0.72f;
    public string ColorRole { get; init; } = "primary";
}

public sealed class CardSpec
{
    public string HeaderTag { get; init; } = "";
    public string Title { get; init; } = "";
    public string ActionButtonLabel { get; init; } = "";
    /// <summary>可选好感度心数；>=0 时在标题下方绘制星露谷原版像素红心条。</summary>
    public int? FriendshipHearts { get; init; }
    public List<TextBlockSpec> BodyBlocks { get; init; } = new();
    public string FooterCaption { get; init; } = "";
}

public sealed class LaidOutTextBlock
{
    public List<string> Lines { get; init; } = new();
    public float Scale { get; init; }
    public string ColorRole { get; init; } = "primary";
    public int LineHeight { get; init; }
    public LayoutRect Bounds { get; init; }
}

public sealed class CardLayoutResult
{
    public LayoutRect CardBounds { get; init; }
    public LayoutRect? ActionButtonBounds { get; init; }
    public LayoutRect? HeartRowBounds { get; init; }
    public int? FriendshipHearts { get; init; }
    public LaidOutTextBlock TitleBlock { get; init; } = new();
    public List<LaidOutTextBlock> BodyBlocks { get; init; } = new();
    public LaidOutTextBlock? FooterBlock { get; init; }
}

/// <summary>
/// 纯 C# 确定性卡片排版引擎：所有坐标、换行与高度全部基于实测文字尺寸计算，
/// 从数学上杜绝中文超出边框或与标签/按钮重叠，并可被单元测试直接断言验证。
/// </summary>
public static class CardLayoutEngine
{
    // 中文排版避头点集合：绝不允许出现在行首
    private static readonly HashSet<char> NoLineStartChars = new(
        "，。、；：！？,.;:!?）)】」』》〉)%％");

    // 避尾点集合：尽量不孤立留在行尾
    private static readonly HashSet<char> NoLineEndChars = new(
        "（(【[「『《〈");

    public static List<string> WrapText(
        string text,
        float scale,
        int maxWidth,
        Func<string, float, TextBoxMetrics> measure)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text) || maxWidth <= 16)
            return lines;

        string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
        foreach (string para in paragraphs)
        {
            if (para.Length == 0)
            {
                lines.Add("");
                continue;
            }

            var paraLines = WrapParagraphSmart(para, scale, maxWidth, measure);
            lines.AddRange(paraLines);
        }

        return lines;
    }

    private static List<string> WrapParagraphSmart(
        string para,
        float scale,
        int maxWidth,
        Func<string, float, TextBoxMetrics> measure)
    {
        var lines = new List<string>();
        var tokens = TokenizeAtomicUnits(para);
        var current = new StringBuilder();

        foreach (string token in tokens)
        {
            string candidate = current.ToString() + token;
            if (current.Length > 0 && measure(candidate, scale).Width > maxWidth)
            {
                string lineStr = current.ToString();

                // 1. 避头点处理：若新 token 以禁行首标点开头，从上一行末尾拽 1 个字下来陪它
                if (token.Length > 0 && NoLineStartChars.Contains(token[0]) && lineStr.Length >= 2)
                {
                    char pulled = lineStr[^1];
                    lineStr = lineStr.Substring(0, lineStr.Length - 1);
                    lines.Add(lineStr.TrimEnd());
                    current.Clear();
                    current.Append(pulled);
                    current.Append(token);
                    continue;
                }

                // 2. 避尾点处理：若上一行以左括号/左引号结尾，把它移到下一行开头
                if (lineStr.Length >= 2 && NoLineEndChars.Contains(lineStr[^1]))
                {
                    char opener = lineStr[^1];
                    lineStr = lineStr.Substring(0, lineStr.Length - 1);
                    lines.Add(lineStr.TrimEnd());
                    current.Clear();
                    current.Append(opener);
                    if (!string.IsNullOrWhiteSpace(token))
                        current.Append(token);
                    continue;
                }

                lines.Add(lineStr.TrimEnd());
                current.Clear();
                if (!string.IsNullOrWhiteSpace(token))
                    current.Append(token.TrimStart());
            }
            else
            {
                current.Append(token);
            }
        }

        if (current.Length > 0)
            lines.Add(current.ToString().TrimEnd());

        // 3. 防孤字（Anti-Widow）：若最后一行仅剩 1~2 个可见字符，从上一行匀 2 个字下来平衡观感
        RebalanceWidowLine(lines, scale, maxWidth, measure);
        return lines;
    }

    /// <summary>
    /// 把短括号进度如 "(1/3)" 及连续数字/英文小词作为原子块，避免被从中间劈成两行。
    /// </summary>
    private static List<string> TokenizeAtomicUnits(string text)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < text.Length)
        {
            // 保护形如 (1/3) / (2/3) / (最爱) 这类短括号整体不被劈断
            if (text[i] is '(' or '（')
            {
                int close = text.IndexOfAny(new[] { ')', '）' }, i + 1);
                if (close > i && close - i <= 6)
                {
                    tokens.Add(text.Substring(i, close - i + 1));
                    i = close + 1;
                    continue;
                }
            }

            // 保护短 ASCII 数字/时间词（如 09:00、21天 里的 21、1/3）不被拦腰切断
            if (text[i] is >= '0' and <= '9')
            {
                int start = i;
                while (i < text.Length && (text[i] is >= '0' and <= '9' || text[i] is ':' or '/' or '.' or '%'))
                    i++;
                if (i - start <= 8)
                {
                    tokens.Add(text.Substring(start, i - start));
                    continue;
                }
                // 超长则回退逐字
                i = start;
            }

            tokens.Add(text[i].ToString());
            i++;
        }
        return tokens;
    }

    private static void RebalanceWidowLine(
        List<string> lines,
        float scale,
        int maxWidth,
        Func<string, float, TextBoxMetrics> measure)
    {
        if (lines.Count < 2)
            return;

        string prev = lines[^2];
        string last = lines[^1];
        int visibleLast = last.Trim().Length;

        if (visibleLast > 2 || visibleLast == 0 || prev.Length < 6)
            return;

        // 尝试从上一行末尾挪 2 个（或 1 个）字到最后一行，确保新行首不是禁头标点且不超宽
        for (int take = 2; take >= 1; take--)
        {
            if (prev.Length - take < 4)
                continue;

            string moved = prev.Substring(prev.Length - take);
            if (NoLineStartChars.Contains(moved[0]))
                continue;

            string newPrev = prev.Substring(0, prev.Length - take).TrimEnd();
            if (newPrev.Length > 0 && NoLineEndChars.Contains(newPrev[^1]))
                continue;

            string newLast = moved.TrimStart() + last;
            if (measure(newLast, scale).Width <= maxWidth)
            {
                lines[^2] = newPrev;
                lines[^1] = newLast;
                return;
            }
        }
    }

    /// <summary>
    /// 计算单行按钮文字在给定按钮宽度内不越界的安全字号缩放（超出可用宽度时按比例收缩）。
    /// </summary>
    public static float ComputeFittedTextScale(float measuredWidth, int containerWidth, float baseScale, int horizontalPadding = 12)
    {
        float availW = Math.Max(20f, containerWidth - horizontalPadding);
        if (measuredWidth <= availW || measuredWidth <= 0.01f)
            return baseScale;
        return Math.Max(0.45f, baseScale * (availW / measuredWidth));
    }

    public static CardLayoutResult LayoutCard(
        CardSpec spec,
        int cardX,
        int cardY,
        int cardWidth,
        ThemeMetrics metrics,
        Func<string, float, TextBoxMetrics> measure)
    {
        int padX = Math.Max(8, metrics.CardPaddingX);
        int padY = Math.Max(8, metrics.CardPaddingY);
        int innerX = cardX + padX;
        int innerW = Math.Max(80, cardWidth - padX * 2);
        int curY = cardY + padY;

        // 1. 可选右侧动作按钮（如「锁定」「+关注」），预先留出水平空间避免与标题重叠
        LayoutRect? actionBtnRect = null;
        int titleMaxW = innerW;
        if (!string.IsNullOrWhiteSpace(spec.ActionButtonLabel))
        {
            var btnTextSize = measure(spec.ActionButtonLabel, metrics.CaptionScale);
            int btnW = (int)Math.Ceiling(btnTextSize.Width) + 18;
            int btnH = (int)Math.Ceiling(btnTextSize.Height) + 8;
            actionBtnRect = new LayoutRect(cardX + cardWidth - padX - btnW, curY - 1, btnW, btnH);
            titleMaxW = Math.Max(60, innerW - btnW - 10);
        }

        // 2. 标题（带轻量前缀标，不用厚重绿色药丸）
        string fullTitle = string.IsNullOrWhiteSpace(spec.HeaderTag)
            ? spec.Title
            : $"[{spec.HeaderTag}] {spec.Title}";
        var titleLines = WrapText(fullTitle, metrics.TitleScale, titleMaxW, measure);
        int titleLineH = ComputeLineHeight(metrics.TitleScale, metrics.LineSpacing, measure);
        int titleBlockH = Math.Max(titleLines.Count, 1) * titleLineH;
        int titleMaxLineW = MeasureMaxLineWidth(titleLines, metrics.TitleScale, measure);

        var titleBlock = new LaidOutTextBlock
        {
            Lines = titleLines,
            Scale = metrics.TitleScale,
            ColorRole = "title",
            LineHeight = titleLineH,
            Bounds = new LayoutRect(innerX, curY, titleMaxLineW, titleBlockH)
        };

        int headerRowBottom = titleBlock.Bounds.Bottom;
        if (actionBtnRect.HasValue)
            headerRowBottom = Math.Max(headerRowBottom, actionBtnRect.Value.Bottom);

        curY = headerRowBottom + metrics.BlockGap;

        // 2.5 可选星露谷原版像素好感红心行
        LayoutRect? heartRowBounds = null;
        if (spec.FriendshipHearts.HasValue)
        {
            int hearts = Math.Max(0, spec.FriendshipHearts.Value);
            int maxHearts = hearts > 10 ? 14 : 10;
            int heartW = 14;
            int heartH = 12;
            int gap = 3;
            int rowW = maxHearts * heartW + (maxHearts - 1) * gap;
            heartRowBounds = new LayoutRect(innerX, curY, Math.Min(rowW, innerW), heartH);
            curY += heartH + metrics.BlockGap;
        }

        // 3. 正文块（L1 / L2 / L3 或库存/日程等）
        var bodyResults = new List<LaidOutTextBlock>();
        foreach (var block in spec.BodyBlocks)
        {
            if (string.IsNullOrWhiteSpace(block.Text))
                continue;

            var lines = WrapText(block.Text, block.Scale, innerW, measure);
            if (lines.Count == 0)
                continue;

            int lineH = ComputeLineHeight(block.Scale, metrics.LineSpacing, measure);
            int blockH = lines.Count * lineH;
            int maxW = MeasureMaxLineWidth(lines, block.Scale, measure);

            bodyResults.Add(new LaidOutTextBlock
            {
                Lines = lines,
                Scale = block.Scale,
                ColorRole = block.ColorRole,
                LineHeight = lineH,
                Bounds = new LayoutRect(innerX, curY, maxW, blockH)
            });

            curY += blockH + metrics.BlockGap;
        }

        // 4. 底部次要操作提示
        LaidOutTextBlock? footerBlock = null;
        if (!string.IsNullOrWhiteSpace(spec.FooterCaption))
        {
            var footerLines = WrapText(spec.FooterCaption, metrics.CaptionScale, innerW, measure);
            int footerLineH = ComputeLineHeight(metrics.CaptionScale, Math.Max(3, metrics.LineSpacing - 2), measure);
            int footerH = footerLines.Count * footerLineH;
            int maxW = MeasureMaxLineWidth(footerLines, metrics.CaptionScale, measure);

            footerBlock = new LaidOutTextBlock
            {
                Lines = footerLines,
                Scale = metrics.CaptionScale,
                ColorRole = "muted",
                LineHeight = footerLineH,
                Bounds = new LayoutRect(innerX, curY, maxW, footerH)
            };

            curY += footerH;
        }
        else if (bodyResults.Count > 0)
        {
            // 没有 footer 时收回最后一个多余的 blockGap
            curY -= metrics.BlockGap;
        }

        int totalH = (curY - cardY) + padY;
        return new CardLayoutResult
        {
            CardBounds = new LayoutRect(cardX, cardY, cardWidth, totalH),
            ActionButtonBounds = actionBtnRect,
            HeartRowBounds = heartRowBounds,
            FriendshipHearts = spec.FriendshipHearts,
            TitleBlock = titleBlock,
            BodyBlocks = bodyResults,
            FooterBlock = footerBlock
        };
    }

    public static int ComputeLineHeight(float scale, int lineSpacing, Func<string, float, TextBoxMetrics> measure)
    {
        float glyphH = measure("中Ag", scale).Height;
        return (int)Math.Ceiling(glyphH) + Math.Max(2, lineSpacing);
    }

    private static int MeasureMaxLineWidth(IReadOnlyList<string> lines, float scale, Func<string, float, TextBoxMetrics> measure)
    {
        float maxW = 0f;
        foreach (string line in lines)
        {
            if (line.Length == 0)
                continue;
            float w = measure(line, scale).Width;
            if (w > maxW)
                maxW = w;
        }
        return (int)Math.Ceiling(maxW);
    }
}
