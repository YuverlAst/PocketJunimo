using System.Text;
using System.Text.RegularExpressions;
using PocketJunimo.Core;

namespace PocketJunimo.AI;

/// <summary>
/// 对 AI 生成的「今日顺路动线」做确定性后处理，从结构上杜绝“第一步叫带礼、后面却跳过没送”的自回归前后矛盾：
/// 1) 扫描实际被安排送礼的 NPC（排除跳过/不顺路/勿送等否定子句），反推出精确的礼物与来源箱子；
/// 2) 清洗未安排送礼的孤儿礼物（防止模型不听提示词仍在出门步偷塞多余礼物）；
/// 3) 在顶部自动汇总一条与后续步骤 100% 闭环一致的「出门携带」清单。
/// </summary>
public static class RouteCarryListBuilder
{
    private static readonly string[] SkipClauseKeywords =
    {
        "跳过", "不顺路", "暂不送", "今日不送", "今天不送", "改日", "明日再", "明天再",
        "不送礼", "不给", "全程不可见", "暂不可见", "不用送", "无需送"
    };

    private static readonly string[] NegatedNoteKeywords =
    {
        "别送", "勿送", "不要送", "不送", "别当礼", "勿当礼", "别拿来送", "别拿去送",
        "别动", "留着", "慎送", "别给", "勿给", "不要给", "不给"
    };

    private static readonly string[] DeliveryVerbs =
    {
        "送", "给", "递", "赠"
    };

    private static readonly string[] PackingVerbs =
    {
        "带", "取", "拿", "备", "携"
    };

    private static readonly Regex ParentheticalRegex = new(@"[（(][^）)]*[）)]", RegexOptions.Compiled);
    private static readonly Regex ClauseSplitRegex = new(@"[。；;！!\r\n]+", RegexOptions.Compiled);
    private static readonly Regex SubClauseSplitRegex = new(@"[，,]+", RegexOptions.Compiled);

    public static string Apply(string rawAdvice, IReadOnlyList<NpcProfile> trackedNpcs)
    {
        if (string.IsNullOrWhiteSpace(rawAdvice) || trackedNpcs is null || trackedNpcs.Count == 0)
            return rawAdvice;

        var eligibleNpcs = trackedNpcs
            .Where(n => !string.IsNullOrWhiteSpace(n.DisplayName)
                && (n.IsTracked || n.IsBirthdayToday)
                && (n.CanGiftToday || n.IsBirthdayToday))
            .ToList();

        if (eligibleNpcs.Count == 0)
            return rawAdvice;

        // 1. 解析实际被安排送礼的 NPC 与礼物
        var scheduled = ExtractScheduledDeliveries(rawAdvice, eligibleNpcs);
        var scheduledNpcIds = new HashSet<string>(
            scheduled.Select(s => s.NpcKey),
            StringComparer.OrdinalIgnoreCase);
        var scheduledGiftNames = new HashSet<string>(
            scheduled.Select(s => s.Gift.DisplayName),
            StringComparer.OrdinalIgnoreCase);

        // 2. 收集“只属于未被安排的 NPC”的孤儿礼物名（按长度降序，避免短名误伤长名）
        var orphanGiftNames = eligibleNpcs
            .Where(n => !scheduledNpcIds.Contains(GetNpcKey(n)))
            .SelectMany(GetAllOwnedGifts)
            .Select(g => g.DisplayName)
            .Where(name => !string.IsNullOrWhiteSpace(name) && !scheduledGiftNames.Contains(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(name => name.Length)
            .ToList();

        // 3. 清洗非送礼行中的孤儿礼物提及（兜底模型忽略提示词仍在第一步乱塞礼物）
        string cleanedAdvice = orphanGiftNames.Count > 0
            ? StripOrphanGiftsFromPackingLines(rawAdvice, orphanGiftNames, eligibleNpcs, scheduledNpcIds)
            : rawAdvice.Trim();

        // 4. 若无任何安排送礼的 NPC，直接返回清洗后的文本（不加出门携带行）
        if (scheduled.Count == 0)
            return cleanedAdvice;

        // 5. 汇总「出门携带」清单（同礼物同来源合并数量，且受真实库存上限约束），置顶展示
        string carryHeader = BuildCarryHeader(scheduled, eligibleNpcs);
        if (string.IsNullOrWhiteSpace(carryHeader))
            return cleanedAdvice;

        // 避免重复叠加
        if (cleanedAdvice.StartsWith("出门携带：", StringComparison.Ordinal))
            return cleanedAdvice;

        return $"{carryHeader}\n{cleanedAdvice}";
    }

    private sealed record ScheduledDelivery(string NpcKey, GiftMatchItem Gift);

    private static List<ScheduledDelivery> ExtractScheduledDeliveries(string text, List<NpcProfile> eligibleNpcs)
    {
        var result = new List<ScheduledDelivery>();
        var matchedNpcKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string rawClause in ClauseSplitRegex.Split(text))
        {
            string clause = rawClause.Trim();
            if (string.IsNullOrEmpty(clause))
                continue;

            // 整句是跳过/不顺路/不送礼的否定句，直接忽略
            if (ContainsAny(clause, SkipClauseKeywords))
                continue;

            // 先剔除括号里的否定提醒，例如“（别送紫水晶）”“（勿送伐木秘事）”
            string positiveClause = StripNegatedParentheticals(clause);
            if (string.IsNullOrWhiteSpace(positiveClause))
                continue;

            // 再按逗号拆出小分句，过滤掉诸如“甜豌豆别当礼送”“辣椒留着献祭别送”这类否定提醒分句
            var subClauses = SubClauseSplitRegex.Split(positiveClause)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0 && !ContainsAny(s, NegatedNoteKeywords))
                .ToList();
            if (subClauses.Count == 0)
                continue;

            string filteredClause = string.Join("，", subClauses);

            foreach (var npc in eligibleNpcs)
            {
                string npcKey = GetNpcKey(npc);
                if (matchedNpcKeys.Contains(npcKey))
                    continue;

                if (!filteredClause.Contains(npc.DisplayName, StringComparison.Ordinal))
                    continue;

                var ownedGifts = GetAllOwnedGifts(npc)
                    .OrderByDescending(g => g.DisplayName.Length)
                    .ToList();
                if (ownedGifts.Count == 0)
                    continue;

                // 先在包含该 NPC 名字的小分句中找礼物与动作
                string? npcSubClause = subClauses.FirstOrDefault(sc => sc.Contains(npc.DisplayName, StringComparison.Ordinal));
                bool hasVerbInSub = npcSubClause is not null && ContainsAny(npcSubClause, DeliveryVerbs);
                bool hasVerbInClause = ContainsAny(filteredClause, DeliveryVerbs);

                GiftMatchItem? matchedGift = null;
                if (npcSubClause is not null)
                    matchedGift = ownedGifts.FirstOrDefault(g => npcSubClause.Contains(g.DisplayName, StringComparison.Ordinal));

                if (matchedGift is null && hasVerbInClause)
                    matchedGift = ownedGifts.FirstOrDefault(g => filteredClause.Contains(g.DisplayName, StringComparison.Ordinal));

                // 判定为“明确安排送礼”：句中显式提到礼物，或带送礼动词且有推荐礼
                if (matchedGift is not null || hasVerbInSub || hasVerbInClause)
                {
                    var chosen = matchedGift ?? AdvisorRuleEngine.PickPreferredGift(npc, out _);
                    if (chosen is not null)
                    {
                        matchedNpcKeys.Add(npcKey);
                        result.Add(new ScheduledDelivery(npcKey, chosen));
                    }
                }
            }
        }

        return result;
    }

    private static string StripOrphanGiftsFromPackingLines(
        string rawAdvice,
        List<string> orphanGiftNames,
        List<NpcProfile> eligibleNpcs,
        HashSet<string> scheduledNpcIds)
    {
        var scheduledNpcNames = eligibleNpcs
            .Where(n => scheduledNpcIds.Contains(GetNpcKey(n)))
            .Select(n => n.DisplayName)
            .ToList();

        var lines = rawAdvice.Replace("\r\n", "\n").Split('\n');
        var outLines = new List<string>(lines.Length);

        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
                continue;

            // 只在“含携带/取物动词且不是送礼步骤”的行里清洗孤儿礼物
            bool isPackingLine = ContainsAny(line, PackingVerbs)
                && !scheduledNpcNames.Any(name => line.Contains(name, StringComparison.Ordinal));

            if (isPackingLine)
            {
                foreach (string orphan in orphanGiftNames)
                {
                    if (!line.Contains(orphan, StringComparison.Ordinal))
                        continue;

                    string escaped = Regex.Escape(orphan);
                    // 匹配诸如“、黄水仙×1”“黄水仙×1、”“黄水仙x1”“黄水仙1朵”“和黄水仙”等形式
                    line = Regex.Replace(
                        line,
                        $@"[、和与及]?\s*{escaped}\s*(?:[×xX*]\s*\d+|\d+\s*[个颗朵份把只])?\s*[、]?",
                        match =>
                        {
                            string v = match.Value;
                            bool leadSep = v.StartsWith("、") || v.StartsWith("和") || v.StartsWith("与") || v.StartsWith("及");
                            bool trailSep = v.EndsWith("、");
                            return leadSep && trailSep ? "、" : "";
                        });
                }

                // 清理残留的重复标点或悬空连接词
                line = Regex.Replace(line, @"([带取拿备携])[、，,和与及]+", "$1");
                line = Regex.Replace(line, @"[、]{2,}", "、");
                line = Regex.Replace(line, @"、([，,。；;])", "$1");
                line = Regex.Replace(line, @"([，,])([，,。；;])", "$2");
            }

            if (!string.IsNullOrWhiteSpace(line))
                outLines.Add(line);
        }

        return string.Join("\n", outLines);
    }

    private static string BuildCarryHeader(List<ScheduledDelivery> scheduled, List<NpcProfile> eligibleNpcs)
    {
        var grouped = scheduled
            .GroupBy(s => (
                Name: s.Gift.DisplayName,
                Source: FormatSource(s.Gift.SourceLabel)))
            .Select(g =>
            {
                int requested = g.Count();
                int stock = GetMaxKnownStock(eligibleNpcs, g.Key.Name);
                if (stock > 0 && requested > stock)
                    return $"{g.Key.Name}x{stock}({g.Key.Source}，仅存{stock}个只够送{stock}人)";
                return $"{g.Key.Name}x{requested}({g.Key.Source})";
            })
            .ToList();

        return grouped.Count == 0
            ? ""
            : $"出门携带：{string.Join("、", grouped)}";
    }

    private static int GetMaxKnownStock(List<NpcProfile> npcs, string giftName)
    {
        int maxStock = 0;
        foreach (var npc in npcs)
        {
            int stock = PromptContextBuilder.GetTotalStockForGift(npc, giftName);
            if (stock > maxStock)
                maxStock = stock;
        }
        return maxStock;
    }

    private static string FormatSource(string? sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(sourceLabel) || sourceLabel.Trim() == "背包")
            return "背包已有";
        return sourceLabel.Trim();
    }

    private static string StripNegatedParentheticals(string clause)
    {
        return ParentheticalRegex.Replace(clause, m =>
            ContainsAny(m.Value, NegatedNoteKeywords) ? "" : m.Value);
    }

    private static IEnumerable<GiftMatchItem> GetAllOwnedGifts(NpcProfile npc)
    {
        if (npc.BackpackGifts is not null)
        {
            foreach (var g in npc.BackpackGifts)
                yield return g;
        }
        if (npc.StorageGifts is not null)
        {
            foreach (var g in npc.StorageGifts)
                yield return g;
        }
    }

    private static string GetNpcKey(NpcProfile npc) =>
        string.IsNullOrWhiteSpace(npc.InternalName) ? npc.DisplayName : npc.InternalName;

    private static bool ContainsAny(string text, string[] keywords)
    {
        foreach (string kw in keywords)
        {
            if (text.Contains(kw, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
