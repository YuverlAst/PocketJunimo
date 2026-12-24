namespace PocketJunimo.Core;

/// <summary>
/// 跨季长线里程碑追踪器（100% 确定性 C# 计算，零幻觉、零 Token）：
/// 直接读取存档解锁状态（矿车 / 温室 / 橡树树脂 / 沙漠巴士 / 姜岛船只），
/// 每天最多仅输出 1 条当下最紧迫的跨季提示；采用「目标 -> 为什么 -> 现在干什么(分点) -> 当前进度」极简结构，已解锁自动静默。
/// </summary>
public static class LongTermMilestoneTracker
{
    public sealed record MilestoneAdvice(
        string Id,
        string Title,
        string Level1,
        string Level2,
        string Level3,
        string ShortTradeoffSummary);

    /// <summary>按当前年份、季节与真实存档解锁状态，挑选当下最紧迫的 1 条跨季长线提示（无则返回 null）。</summary>
    public static MilestoneAdvice? EvaluatePrimaryMilestone(DayContextSnapshot ctx)
    {
        if (ctx is null)
            return null;

        string season = (ctx.Season ?? "spring").Trim().ToLowerInvariant();
        int day = ctx.DayOfMonth;

        // 5. 后期平滑衔接：社区中心已修完、威利修船未完成 -> 海港船只（绝不对前期剧透）
        if (ctx.IsCommunityCenterComplete && !ctx.HasIslandUnlocked)
        {
            string batteryStep = season is "summer" or "fall"
                ? "2. 趁夏/秋雷雨天摆避雷针攒 5 组电池组"
                : "2. 留好 5 组电池组（夏/秋雷雨天靠避雷针产出）";
            return new MilestoneAdvice(
                Id: "LONGTERM-ISLAND",
                Title: "目标：修复海港船只",
                Level1: "修好威利鱼店后屋的船可解锁新海域，建议提前留齐 3 样稀缺材料。",
                Level2: $"现在做什么：\n1. 留好 200 硬木与 5 根铱锭\n{batteryStep}",
                Level3: "社区中心已完工，材料凑齐后直接去威利鱼店后门交互即可修复。",
                ShortTradeoffSummary: "威利修船尚缺材料(留200硬木/5电池组/5铱锭)");
        }

        // 0. 前期最高性价比体验升级：仍背着 12 格小背包且资金够买（或已过春中），绝不让新手一直坐牢
        //    （春 11~13 复活节前若资金不足 3000g，先留钱买草莓种子，节后再扩）
        bool savingForStrawberry = ctx.Year <= 1 && season == "spring" && day is >= 11 and <= 13 && ctx.Money < 3000;
        if (ctx.MaxInventorySlots is > 0 and <= 12
            && !savingForStrawberry
            && (ctx.Money >= 2000 || ctx.Year >= 2 || season != "spring" || day >= 14))
        {
            string moneyStatus = ctx.Money >= 2000
                ? $"当前资金 {ctx.Money}g 已够，皮埃尔开门（非周三 09:00-17:00）即可顺路购买。"
                : $"当前资金 {ctx.Money}g，距离 2,000g 还差 {2000 - ctx.Money}g。";
            return new MilestoneAdvice(
                Id: "LONGTERM-BACKPACK",
                Title: "目标：优先扩充 24 格背包",
                Level1: "12 格背包下矿和钓鱼很快装满被迫丢东西，是开荒期性价比最高的体验升级。",
                Level2: "现在做什么：\n1. 攒够 2,000g 去皮埃尔杂货店柜台右侧点红色背包\n2. 扩到 24 格后下矿、采集、送礼都不再频繁折返",
                Level3: moneyStatus,
                ShortTradeoffSummary: ctx.Money >= 2000
                    ? "仍为12格背包且资金已够，优先花2000g去皮埃尔扩24格"
                    : $"仍为12格背包，优先留2000g去皮埃尔扩24格(差{2000 - ctx.Money}g)");
        }

        // 1. 限时防错过优先于常驻基建：春末（18~28日）温室春季作物留样，绝不被未解锁矿车遮挡
        if (!ctx.HasGreenhouseUnlocked
            && !ctx.IsJojaRoute
            && season == "spring"
            && day >= 18
            && (ctx.UncompletedPantryBundles.Count == 0
                || ctx.UncompletedPantryBundles.Any(b => b.Contains("春") || b.Contains("品质"))))
        {
            string pantryProgress = ctx.UncompletedPantryBundles.Count > 0
                ? $"茶水间还差 {ctx.UncompletedPantryBundles.Count} 包：{string.Join("、", ctx.UncompletedPantryBundles)}。"
                : "完成社区中心茶水间全部收集包即可解锁温室。";
            return new MilestoneAdvice(
                Id: "LONGTERM-GREENHOUSE",
                Title: "目标：春末留齐温室作物",
                Level1: "冬天室外不能种地，春季作物错过要等一整年，出货前务必先留样。",
                Level2: "本季做什么：\n1. 留齐 4 种春作物：防风草、四季豆、花椰菜、土豆\n2. 尽量攒 5 个金星防风草（高品质包 4 选 3）",
                Level3: pantryProgress,
                ShortTradeoffSummary: "温室未解锁(春末限时：务必留齐春作物与5金星防风草)");
        }

        // 1.5 耕种已满 6 级且农场 0 洒水器（非冬季）：提醒造优质洒水器彻底解放浇水体力
        if (ctx.FarmSprinklerCount == 0
            && ctx.FarmingLevel >= 6
            && season != "winter"
            && ctx.Year <= 2
            && (season is "spring" or "summer" || ctx.HasGreenhouseUnlocked))
        {
            string mineHint = ctx.DeepestMineLevel is >= 0 and < 80
                ? $"当前矿井最深 {ctx.DeepestMineLevel} 层，推进到 80 层即可稳定挖金矿造优质洒水器。"
                : "每台优质洒水器只需 1 铁锭 + 1 金锭 + 1 精炼石英，可自动浇周围 8 格。";
            return new MilestoneAdvice(
                Id: "LONGTERM-SPRINKLERS",
                Title: "目标：铺优质洒水器解放双手",
                Level1: "你已解锁优质洒水器配方但农场尚无洒水器，铺开后每天省下大半浇水体力。",
                Level2: "现在做什么：\n1. 凑铁锭 + 金锭 + 精炼石英（石英放熔炉烧）\n2. 在制造栏做优质洒水器铺到农田，腾出体力下矿/钓鱼",
                Level3: mineHint,
                ShortTradeoffSummary: "耕种已6级但农场0洒水器，优先凑铁金锭造优质洒水器解放体力");
        }

        // 2. 矿车传送（锅炉房）：第 1 年春中 / 夏初性价比最高
        if (!ctx.HasMinecartsUnlocked && ctx.Year <= 1 && ((season == "spring" && day >= 14) || (season == "summer" && day <= 12)))
        {
            if (ctx.IsJojaRoute)
            {
                return new MilestoneAdvice(
                    Id: "LONGTERM-MINECART",
                    Title: "目标：修通矿车传送",
                    Level1: "矿车修通后可秒达矿井/镇上/巴士站，是前期最省时间的基建。",
                    Level2: "现在做什么：\n1. 优先攒够 15,000g\n2. 去 Joja 社区发展表勾选解锁矿车",
                    Level3: $"当前资金：{ctx.Money}g（距离 15,000g 还差 {Math.Max(0, 15000 - ctx.Money)}g）。",
                    ShortTradeoffSummary: "矿车未解锁(Joja需15000g，前期性价比最高基建)");
            }

            string mineProgress = ctx.DeepestMineLevel >= 0
                ? $"当前矿井最深 {ctx.DeepestMineLevel} 层；"
                : "";
            string boilerProgress = ctx.UncompletedBoilerBundles.Count > 0
                ? $"{mineProgress}锅炉房还差 {ctx.UncompletedBoilerBundles.Count} 包：{string.Join("、", ctx.UncompletedBoilerBundles)}。"
                : $"{mineProgress}矿井推进到 80 层左右即可凑齐锅炉房全部材料（顺带拿金矿造洒水器）。";
            return new MilestoneAdvice(
                Id: "LONGTERM-MINECART",
                Title: "目标：修通矿车传送",
                Level1: "锅炉房最快能修好，修通后往返矿井/镇上/巴士站省掉大半跑路时间。",
                Level2: "现在做什么：\n1. 下矿留一份铜/铁/金锭，别全花光\n2. 留一份石英/地晶/泪晶/火石英\n3. 留史莱姆泥、蝙蝠翼与太阳/虚空精华",
                Level3: boilerProgress,
                ShortTradeoffSummary: ctx.UncompletedBoilerBundles.Count > 0
                    ? $"矿车锅炉房尚差：{string.Join("/", ctx.UncompletedBoilerBundles.Take(2))}"
                    : "矿车未解锁(下矿留石英/地晶/泪晶/火石英修锅炉房)");
        }

        // 3. 温室解锁（茶水间）：跨春/夏/秋三季分阶段聚焦
        if (!ctx.HasGreenhouseUnlocked)
        {
            if (ctx.IsJojaRoute && (season is "fall" or "winter" || ctx.Year >= 2))
            {
                return new MilestoneAdvice(
                    Id: "LONGTERM-GREENHOUSE",
                    Title: "目标：入冬前解锁温室",
                    Level1: "冬天室外不能种常规作物，早解温室才能全年稳定赚钱不断收。",
                    Level2: "现在做什么：\n1. 入冬前优先留足 35,000g 预算\n2. 去 Joja 社区发展表直接解锁温室",
                    Level3: $"当前资金：{ctx.Money}g（距离 35,000g 还差 {Math.Max(0, 35000 - ctx.Money)}g）。",
                    ShortTradeoffSummary: "温室未解锁(Joja需35000g，入冬前刚需)");
            }

            if (!ctx.IsJojaRoute)
            {
                string pantryProgress = ctx.UncompletedPantryBundles.Count > 0
                    ? $"茶水间还差 {ctx.UncompletedPantryBundles.Count} 包：{string.Join("、", ctx.UncompletedPantryBundles)}。"
                    : "完成社区中心茶水间全部收集包即可解锁温室。";

                // 春末：若春季/高品质以外场景触发
                if (season == "spring" && day >= 16)
                {
                    return new MilestoneAdvice(
                        Id: "LONGTERM-GREENHOUSE",
                        Title: "目标：入冬前解锁温室",
                        Level1: "冬天室外不能种地，春季作物错过要等一年，出货前先留样。",
                        Level2: "本季做什么：\n1. 留齐 4 种春作物：防风草、四季豆、花椰菜、土豆\n2. 尽量攒 5 个金星防风草（高品质包 4 选 3）",
                        Level3: pantryProgress,
                        ShortTradeoffSummary: "温室未解锁(春末留齐春作物与5金星防风草)");
                }

                // 夏季中后：聚焦留夏作物 + 按真实建筑状态引导建/升筒仓、鸡舍、畜棚与工匠
                if (season == "summer" && day >= 13)
                {
                    string buildingStep = BuildSummerAnimalBuildingStep(ctx);
                    return new MilestoneAdvice(
                        Id: "LONGTERM-GREENHOUSE",
                        Title: "目标：入冬前解锁温室",
                        Level1: "冬天室外不能种地，温室需要动物与加工品（养成周期长，夏天要提前动工）。",
                        Level2: $"本季做什么：\n1. 留齐夏作物：番茄、辣椒、蓝莓、甜瓜（金星甜瓜留 5 个）\n2. {buildingStep}\n3. 备好罐头瓶/蜂箱/压酪机凑工匠包",
                        Level3: pantryProgress,
                        ShortTradeoffSummary: ctx.UncompletedPantryBundles.Count > 0
                            ? $"温室未解(茶水间差{ctx.UncompletedPantryBundles.Count}包，{buildingStep})"
                            : $"温室未解锁({buildingStep})");
                }

                // 秋季：最后冲刺查漏补缺
                if (season == "fall")
                {
                    return new MilestoneAdvice(
                        Id: "LONGTERM-GREENHOUSE",
                        Title: "目标：入冬前解锁温室",
                        Level1: "秋天是入冬前修好温室的最后窗口，修好后冬天即可无缝种高价作物。",
                        Level2: "本季做什么：\n1. 留齐秋作物：玉米、茄子、南瓜、山药（南瓜最晚秋15日种）\n2. 补齐动物大号蛋奶与工匠加工品\n3. 周五/周日顺路逛猪车碰运气补缺项",
                        Level3: pantryProgress,
                        ShortTradeoffSummary: ctx.UncompletedPantryBundles.Count > 0
                            ? $"入冬冲温室(茶水间尚差：{string.Join("/", ctx.UncompletedPantryBundles.Take(2))})"
                            : "入冬前冲刺完成茶水间解锁温室");
                }
            }
        }

        // 4. 橡树树脂（跨季酿酒前置）：第 1 年夏初挂采集器
        if (ctx.Year <= 1 && season == "summer" && day is >= 1 and <= 12)
        {
            return new MilestoneAdvice(
                Id: "LONGTERM-OAKRESIN",
                Title: "目标：备战秋季酿酒",
                Level1: "做小桶刚需橡树树脂（每滴要等 7~8 天），夏初挂采集器刚好秋天够用。",
                Level2: "现在做什么：\n1. 造 3~6 个树液采集器\n2. 挂在农场或矿井外/巴士站的橡树上（树干偏浅、挂橡子）",
                Level3: "若不打算走酿酒流可忽略；想走酿酒流的话，树脂攒得越早秋天收益翻倍越快。",
                ShortTradeoffSummary: "若计划秋季酿酒，夏初可提前给橡树挂采集器");
        }

        // 5. 沙漠巴士（金库）
        if (!ctx.HasBusUnlocked && (season == "winter" || ctx.Year >= 2))
        {
            string costText = ctx.IsJojaRoute ? "40,000g（Joja）" : "42,500g（社区中心金库）";
            int needGold = ctx.IsJojaRoute ? 40000 : 42500;
            string mineStep = ctx.DeepestMineLevel >= 120
                ? "2. 矿井已通 120 层，巴士修通后即可直接下头骨山洞"
                : (ctx.DeepestMineLevel >= 0
                    ? $"2. 顺手冲矿井 120 层拿骷髅钥匙（当前最深 {ctx.DeepestMineLevel} 层）"
                    : "2. 顺手冲矿井 120 层拿骷髅钥匙");
            return new MilestoneAdvice(
                Id: "LONGTERM-BUS",
                Title: "目标：修复沙漠巴士",
                Level1: "修通巴士后可去沙漠买杨桃种子、下头骨山洞挖铱矿，是中后期核心跳板。",
                Level2: $"现在做什么：\n1. 留出 {costText} 预算\n{mineStep}",
                Level3: $"当前资金：{ctx.Money}g（距离修巴士还差 {Math.Max(0, needGold - ctx.Money)}g）。",
                ShortTradeoffSummary: $"沙漠巴士未修(需{costText}，解锁杨桃与头骨山洞)");
        }

        return null;
    }

    private static string BuildSummerAnimalBuildingStep(DayContextSnapshot ctx)
    {
        if (ctx.HighestCoopTier < 0 && ctx.HighestBarnTier < 0)
            return "尽早建/升鸡舍畜棚（养大产大号蛋奶需数周）";

        bool hasSilo = ctx.HayCapacity > 0;
        if (!hasSilo && ctx.HighestCoopTier <= 0 && ctx.HighestBarnTier <= 0)
            return "先找罗宾建筒仓(100g+100石+10黏土+5铜锭)，再建鸡舍(4000g)与畜棚(6000g)";
        if (ctx.HighestCoopTier <= 0 && ctx.HighestBarnTier <= 0)
            return "找罗宾建鸡舍(4000g+300木+100石)与畜棚(6000g+350木+150石)";
        if (ctx.HighestCoopTier <= 0)
            return "已有畜棚，尽早找罗宾补建鸡舍(4000g+300木+100石)并升大畜棚";
        if (ctx.HighestBarnTier <= 0)
            return "已有鸡舍，尽早找罗宾补建畜棚(6000g+350木+150石)并升大鸡舍";
        if (ctx.HighestCoopTier < 2 || ctx.HighestBarnTier < 2)
            return "尽早找罗宾升级大鸡舍/大畜棚，才能养出大号蛋奶与鸭毛/山羊奶";
        return "保持动物心情与产线，补齐大号蛋奶与工匠加工品";
    }

    public static ProgressiveTip? BuildPrimaryTip(DayContextSnapshot ctx)
    {
        var advice = EvaluatePrimaryMilestone(ctx);
        if (advice is null)
            return null;

        return new ProgressiveTip
        {
            Id = advice.Id,
            Tag = "长线",
            Title = advice.Title,
            Level1 = advice.Level1,
            Level2 = advice.Level2,
            Level3 = advice.Level3,
            Priority = 55,
            IsSpecialAlert = false
        };
    }
}
