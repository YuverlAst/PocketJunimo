namespace PocketJunimo.UI;

public sealed class CachedSummaryBanner
{
    public LayoutRect Bounds { get; init; }
    public List<string> Lines { get; init; } = new();
    public float Scale { get; init; }
    public int LineHeight { get; init; }
    public int PadX { get; init; }
    public int PadY { get; init; }
}

public sealed class CachedEmptyNotice
{
    public int StartY { get; init; }
    public List<string> Lines { get; init; } = new();
    public float Scale { get; init; }
    public int LineHeight { get; init; }
}

public sealed class CachedCardItem
{
    public string Id { get; init; } = "";
    public CardLayoutResult Layout { get; init; } = null!;
    public bool IsInteractive { get; init; } = true;
    public bool IsAlert { get; init; }
    public string? ActionButtonLabel { get; init; }
    public bool ActionButtonActive { get; init; }
    public string? ActiveButtonColorRole { get; init; }
    public string? CardAccentColorRole { get; init; }
    public Action? PrimaryAction { get; init; }
    public Action? SecondaryAction { get; init; }
}

/// <summary>
/// 手机主界面内容坐标系布局缓存与视口剔除辅助器（纯 C#，零游戏/图形库依赖，支持直接单测）。
/// 缓存内容以 (0, 0) 为原点存储排版结果；滚动与切换焦点时只做坐标偏移，零重排、零文字测量。
/// </summary>
public sealed class PhoneLayoutCache
{
    public bool IsDirty { get; private set; } = true;
    public int CachedContentWidth { get; private set; }
    public bool CachedGamepadMode { get; private set; }
    public string? CachedAdvisorSignature { get; private set; }
    public int TotalHeight { get; private set; }

    public CachedSummaryBanner? SummaryBanner { get; private set; }
    public CachedEmptyNotice? EmptyNotice { get; private set; }
    public List<CachedCardItem> AllCards { get; } = new();
    public List<CachedCardItem> InteractiveCards { get; } = new();

    public void MarkDirty()
    {
        IsDirty = true;
    }

    public bool NeedsRebuild(int contentWidth, bool gamepadMode, string? advisorSignature)
    {
        if (IsDirty)
            return true;
        if (CachedContentWidth != contentWidth || CachedGamepadMode != gamepadMode)
            return true;
        if (!string.Equals(CachedAdvisorSignature, advisorSignature, StringComparison.Ordinal))
            return true;
        return false;
    }

    public void Commit(
        int contentWidth,
        bool gamepadMode,
        string? advisorSignature,
        int totalHeight,
        CachedSummaryBanner? summaryBanner,
        CachedEmptyNotice? emptyNotice,
        IEnumerable<CachedCardItem> cards)
    {
        CachedContentWidth = contentWidth;
        CachedGamepadMode = gamepadMode;
        CachedAdvisorSignature = advisorSignature;
        TotalHeight = Math.Max(0, totalHeight);
        SummaryBanner = summaryBanner;
        EmptyNotice = emptyNotice;

        AllCards.Clear();
        InteractiveCards.Clear();
        foreach (var card in cards)
        {
            AllCards.Add(card);
            if (card.IsInteractive)
                InteractiveCards.Add(card);
        }

        IsDirty = false;
    }

    /// <summary>
    /// 判定内容坐标系下的纵向区间 [contentTop, contentBottom] 在叠加 originY 后是否与视口相交。
    /// 用于绘制阶段视口剔除，彻底跳过滚出屏幕外的卡片渲染与 SpriteBatch 状态切换。
    /// </summary>
    public static bool IsRangeVisible(
        int contentTop,
        int contentBottom,
        int originY,
        int viewportTop,
        int viewportBottom,
        int margin = 4)
    {
        int screenTop = originY + contentTop;
        int screenBottom = originY + contentBottom;
        return screenBottom >= viewportTop - margin && screenTop <= viewportBottom + margin;
    }

    /// <summary>
    /// 判定卡片在当前滚动偏移下是否足够可见（用于手柄/滚轮焦点同步）。
    /// </summary>
    public static bool IsCardVisibleInViewport(
        LayoutRect contentBounds,
        int originY,
        int viewportTop,
        int viewportBottom,
        int inset = 8)
    {
        int top = originY + contentBounds.Y;
        int bottom = originY + contentBounds.Bottom;
        return bottom > viewportTop + inset && top < viewportBottom - inset;
    }

    public static (int ContentX, int ContentY) ScreenToContent(int screenX, int screenY, int originX, int originY)
        => (screenX - originX, screenY - originY);

    public static bool ContainsPoint(LayoutRect rect, int x, int y)
        => x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom;

    public static int FindNearestVisibleInteractiveIndex(
        IReadOnlyList<CachedCardItem> interactiveCards,
        int originY,
        int viewportTop,
        int viewportBottom,
        bool preferTop)
    {
        if (interactiveCards.Count == 0)
            return -1;

        int fallback = -1;
        if (preferTop)
        {
            for (int i = 0; i < interactiveCards.Count; i++)
            {
                var b = interactiveCards[i].Layout.CardBounds;
                int top = originY + b.Y;
                int bottom = originY + b.Bottom;
                if (bottom <= viewportTop + 8 || top >= viewportBottom - 8)
                    continue;
                if (top >= viewportTop - 8)
                    return i;
                if (fallback < 0)
                    fallback = i;
            }
        }
        else
        {
            for (int i = interactiveCards.Count - 1; i >= 0; i--)
            {
                var b = interactiveCards[i].Layout.CardBounds;
                int top = originY + b.Y;
                int bottom = originY + b.Bottom;
                if (bottom <= viewportTop + 8 || top >= viewportBottom - 8)
                    continue;
                if (bottom <= viewportBottom + 8)
                    return i;
                if (fallback < 0)
                    fallback = i;
            }
        }

        return fallback;
    }

    public static int ComputeScrollToEnsureVisible(
        LayoutRect contentBounds,
        int currentScroll,
        int maxScroll,
        int viewportTop,
        int viewportBottom,
        int topPad = 10,
        int margin = 12)
    {
        int originY = viewportTop + topPad - currentScroll;
        int screenTop = originY + contentBounds.Y;
        int screenBottom = originY + contentBounds.Bottom;

        if (screenTop < viewportTop)
            return Math.Max(0, currentScroll - (viewportTop - screenTop + margin));
        if (screenBottom > viewportBottom)
            return Math.Min(maxScroll, currentScroll + (screenBottom - viewportBottom + margin));
        return currentScroll;
    }

    public static CachedSummaryBanner BuildSummaryBanner(
        string summaryText,
        int width,
        float scale,
        int padX,
        int padY,
        int weatherIconReserve,
        Func<string, float, TextBoxMetrics> measure)
    {
        var lines = CardLayoutEngine.WrapText(summaryText, scale, width - padX * 2 - weatherIconReserve, measure);
        int lineH = CardLayoutEngine.ComputeLineHeight(scale, 4, measure);
        int glyphH = (int)Math.Ceiling(measure("中Ag", scale).Height);
        int textH = lines.Count <= 1 ? glyphH : (lines.Count - 1) * lineH + glyphH;
        return new CachedSummaryBanner
        {
            Bounds = new LayoutRect(0, 0, width, textH + padY * 2),
            Lines = lines,
            Scale = scale,
            LineHeight = lineH,
            PadX = padX,
            PadY = padY
        };
    }

    public static CachedEmptyNotice BuildEmptyNotice(
        string text,
        int startY,
        int width,
        float scale,
        int lineSpacing,
        Func<string, float, TextBoxMetrics> measure)
    {
        var lines = CardLayoutEngine.WrapText(text, scale, width - 12, measure);
        int lh = CardLayoutEngine.ComputeLineHeight(scale, lineSpacing, measure);
        return new CachedEmptyNotice { StartY = startY, Lines = lines, Scale = scale, LineHeight = lh };
    }

    public static List<TextBlockSpec> BuildSemanticAdvisorBlocks(string replyBody, float scale)
    {
        var blocks = new List<TextBlockSpec>();
        if (string.IsNullOrWhiteSpace(replyBody))
            return blocks;

        string[] lines = replyBody.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0)
                continue;

            blocks.Add(new TextBlockSpec
            {
                Text = line,
                Scale = scale,
                ColorRole = ClassifyAdvisorLineColorRole(line)
            });
        }

        if (blocks.Count == 0)
            blocks.Add(new TextBlockSpec { Text = replyBody, Scale = scale, ColorRole = "primary" });

        return blocks;
    }

    public static string ClassifyAdvisorLineColorRole(string line)
    {
        if (line.StartsWith("出门携带", StringComparison.Ordinal))
            return "green";
        if (line.StartsWith("留着别送", StringComparison.Ordinal) || line.Contains("严禁") || line.Contains("别乱卖"))
            return "alert";
        if (line.StartsWith("先做", StringComparison.Ordinal) || line.StartsWith("钱怎么留", StringComparison.Ordinal) || line.StartsWith("顺路献祭", StringComparison.Ordinal))
            return "gold";
        if (line.Contains("送") && (line.Contains("去") || line.Contains("遇") || line.Contains("找")))
            return "blue";
        if (line.Contains("生日") || line.Contains("截止"))
            return "purple";
        return "primary";
    }
}
