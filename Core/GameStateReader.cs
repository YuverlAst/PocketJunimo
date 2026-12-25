using PocketJunimo.Config;
using PocketJunimo.Knowledge;
using StardewValley;
using StardewValley.Quests;

namespace PocketJunimo.Core;

/// <summary>
/// 游戏实时状态快照协调器：单次穿透采集每日上下文、全图库存、收集包、博物馆、任务与 NPC 档案。
/// 室内地图可达性、献祭/博物馆扫描与 NPC 档案组装分别委托给专属模块。
/// </summary>
public sealed class GameStateReader
{
    private readonly GuideRepository _guide;

    public GameStateReader(GuideRepository guide)
    {
        _guide = guide ?? throw new ArgumentNullException(nameof(guide));
    }

    /// <summary>
    /// 单次穿透式全量快照：全图库存、未完成收集包、博物馆可捐藏品均只扫描一次并在各阶段复用。
    /// </summary>
    public (DayContextSnapshot ctx, IReadOnlyList<ProgressiveTip> tips, List<QuestAdvice> quests, List<NpcProfile> npcs) CaptureFullSnapshot(
        ModConfig config,
        AdvisorRuleEngine ruleEngine)
    {
        var ownedItems = InventoryScanner.ScanAllOwnedItems();
        var uncompletedBundleReqs = BundleAndMuseumScanner.ReadUncompletedBundleRequirements();
        var museumSuitableBareIds = BundleAndMuseumScanner.ScanMuseumSuitableBareIds(ownedItems);

        var dayCtx = CaptureDayContext(uncompletedBundleReqs);
        dayCtx.OwnedItemIds = new HashSet<string>(
            ownedItems.Where(o => !string.IsNullOrWhiteSpace(o.BareItemId) && o.Stack > 0).Select(o => o.BareItemId),
            StringComparer.OrdinalIgnoreCase);
        dayCtx.HayInStorage = ownedItems
            .Where(o => string.Equals(o.BareItemId, "178", StringComparison.OrdinalIgnoreCase) && o.Stack > 0)
            .Sum(o => o.Stack);
        dayCtx.ReadyBundleItems = BundleAndMuseumScanner.BuildReadyBundleExtractItems(ownedItems, uncompletedBundleReqs);
        dayCtx.ReadyMuseumItems = BundleAndMuseumScanner.BuildReadyMuseumExtractItems(ownedItems, museumSuitableBareIds);

        var tips = ruleEngine.BuildDailyTips(dayCtx);
        var quests = BuildQuestAdvices(config, dayCtx, ownedItems);
        var npcs = NpcProfileBuilder.BuildNpcProfiles(config, ownedItems, dayCtx, quests, uncompletedBundleReqs, museumSuitableBareIds);
        return (dayCtx, tips, quests, npcs);
    }

    public DayContextSnapshot CaptureDayContext(
        IReadOnlyList<BundleExtractPlanner.BundleSlotRequirement>? preScannedBundleReqs = null)
    {
        string season = Game1.currentSeason ?? "spring";
        int day = Game1.dayOfMonth;
        bool isGreenRainToday = Game1.isGreenRain;
        bool isGreenRainTomorrow = day < 28 && Utility.isGreenRainDay(day + 1, Game1.season);
        bool isRainingTomorrow = isGreenRainTomorrow
            || string.Equals(Game1.weatherForTomorrow, Game1.weather_rain, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Game1.weatherForTomorrow, Game1.weather_lightning, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Game1.weatherForTomorrow, Game1.weather_green_rain, StringComparison.OrdinalIgnoreCase);

        bool isBooksellerToday = false;
        try
        {
            var bookDays = Utility.getDaysOfBooksellerThisSeason();
            isBooksellerToday = bookDays is not null && bookDays.Contains(day);
        }
        catch
        {
            // 兼容极端边界，避免影响核心功能
        }

        bool isFestivalToday = Utility.isFestivalDay(day, Game1.season);
        string festivalName = "";
        if (isFestivalToday)
        {
            try
            {
                var data = Game1.temporaryContent.Load<Dictionary<string, string>>($"Data\\Festivals\\{season}{day}");
                if (data.TryGetValue("name", out string? name))
                    festivalName = name;
            }
            catch
            {
                festivalName = "小镇节日";
            }
        }

        int freeSlots = 0;
        foreach (Item? item in Game1.player.Items)
        {
            if (item is null)
                freeSlots++;
        }

        bool hasHorse = false;
        try
        {
            hasHorse = Game1.player.mount is not null || Utility.findHorse(Guid.Empty) is not null || Game1.getFarm()?.buildings.Any(b => b.buildingType.Value == "Stable") == true;
        }
        catch
        {
            hasHorse = false;
        }

        var farm = Game1.getFarm();
        int farmAnimalCount = 0;
        int hayInSilos = 0;
        int hayCapacity = 0;
        int farmSprinklerCount = 0;
        int highestCoopTier = 0;
        int highestBarnTier = 0;
        try
        {
            if (farm is not null)
            {
                farmAnimalCount = farm.getAllFarmAnimals().Count;
                hayInSilos = Math.Max(0, farm.piecesOfHay.Value);
                hayCapacity = Math.Max(0, farm.GetHayCapacity());

                foreach (var obj in farm.objects.Values)
                {
                    if (obj is not null && obj.IsSprinkler())
                        farmSprinklerCount++;
                }

                foreach (var building in farm.buildings)
                {
                    string bType = building?.buildingType.Value ?? "";
                    if (bType.Equals("Deluxe Coop", StringComparison.OrdinalIgnoreCase))
                        highestCoopTier = Math.Max(highestCoopTier, 3);
                    else if (bType.Equals("Big Coop", StringComparison.OrdinalIgnoreCase))
                        highestCoopTier = Math.Max(highestCoopTier, 2);
                    else if (bType.Equals("Coop", StringComparison.OrdinalIgnoreCase))
                        highestCoopTier = Math.Max(highestCoopTier, 1);
                    else if (bType.Equals("Deluxe Barn", StringComparison.OrdinalIgnoreCase))
                        highestBarnTier = Math.Max(highestBarnTier, 3);
                    else if (bType.Equals("Big Barn", StringComparison.OrdinalIgnoreCase))
                        highestBarnTier = Math.Max(highestBarnTier, 2);
                    else if (bType.Equals("Barn", StringComparison.OrdinalIgnoreCase))
                        highestBarnTier = Math.Max(highestBarnTier, 1);
                }
            }
        }
        catch
        {
            // 忽略农场畜牧与建筑数据读取异常
        }

        int wateringCanLevel = -1;
        int pickaxeLevel = -1;
        int axeLevel = -1;
        bool isToolBeingUpgraded = false;
        try
        {
            isToolBeingUpgraded = Game1.player.toolBeingUpgraded.Value is not null;
            void InspectTool(Item? item)
            {
                if (item is StardewValley.Tools.WateringCan wc)
                    wateringCanLevel = Math.Max(wateringCanLevel, wc.UpgradeLevel);
                else if (item is StardewValley.Tools.Pickaxe pk)
                    pickaxeLevel = Math.Max(pickaxeLevel, pk.UpgradeLevel);
                else if (item is StardewValley.Tools.Axe ax)
                    axeLevel = Math.Max(axeLevel, ax.UpgradeLevel);
            }

            foreach (Item? item in Game1.player.Items)
                InspectTool(item);
            InspectTool(Game1.player.toolBeingUpgraded.Value);
        }
        catch
        {
            // 忽略工具等级读取异常
        }

        var bundleReqs = preScannedBundleReqs ?? BundleAndMuseumScanner.ReadUncompletedBundleRequirements();

        return new DayContextSnapshot
        {
            Year = Game1.year,
            Season = season,
            DayOfMonth = day,
            TimeOfDay = Game1.timeOfDay,
            IsRaining = Game1.isRaining,
            IsLightning = Game1.isLightning,
            IsSnowing = Game1.isSnowing,
            IsGreenRainToday = isGreenRainToday,
            IsGreenRainTomorrow = isGreenRainTomorrow,
            IsRainingTomorrow = isRainingTomorrow,
            DailyLuck = Game1.player.DailyLuck,
            IsFestivalToday = isFestivalToday,
            FestivalName = festivalName,
            IsBooksellerToday = isBooksellerToday,
            IsTravelingCartToday = day % 7 == 5 || day % 7 == 0,
            Money = Game1.player.Money,
            Stamina = (int)Math.Round(Game1.player.Stamina),
            MaxStamina = Game1.player.MaxStamina,
            FreeInventorySlots = freeSlots,
            MaxInventorySlots = Game1.player.MaxItems,
            DeepestMineLevel = Game1.player.deepestMineLevel,
            FarmingLevel = Game1.player.FarmingLevel,
            WateringCanUpgradeLevel = wateringCanLevel,
            PickaxeUpgradeLevel = pickaxeLevel,
            AxeUpgradeLevel = axeLevel,
            IsToolBeingUpgraded = isToolBeingUpgraded,
            FarmSprinklerCount = farmSprinklerCount,
            HighestCoopTier = highestCoopTier,
            HighestBarnTier = highestBarnTier,
            CurrentLocationInternalName = Game1.player.currentLocation?.Name ?? "Farm",
            CurrentLocationName = LocationNameMapper.GetReadableName(
                Game1.player.currentLocation?.Name,
                Game1.player.currentLocation),
            HasHorse = hasHorse,
            IsJojaRoute = Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember"),
            HasMinecartsUnlocked = Game1.MasterPlayer.hasOrWillReceiveMail("ccBoilerRoom"),
            HasGreenhouseUnlocked = Game1.MasterPlayer.hasOrWillReceiveMail("ccPantry"),
            HasBusUnlocked = Game1.MasterPlayer.hasOrWillReceiveMail("ccVault"),
            IsCommunityCenterComplete = Game1.MasterPlayer.hasCompletedCommunityCenter(),
            HasIslandUnlocked = Game1.MasterPlayer.hasOrWillReceiveMail("willyBoatFixed"),
            FarmAnimalCount = farmAnimalCount,
            HayInSilos = hayInSilos,
            HayCapacity = hayCapacity,
            UncompletedBoilerBundles = BundleAndMuseumScanner.ReadUncompletedRoomBundleSummaries("Boiler Room"),
            UncompletedPantryBundles = BundleAndMuseumScanner.ReadUncompletedRoomBundleSummaries("Pantry"),
            MissingBundleItemIds = BundleAndMuseumScanner.ExtractMissingBundleItemIds(bundleReqs),
            UpcomingMilestoneNotes = _guide
                .GetUpcomingMilestones(season, day, Game1.year, lookaheadDays: 7)
                .Take(3)
                .Select(x => $"{x.DaysUntil}天后({x.Milestone.StartDay}日)：{x.Milestone.Title}（{x.Milestone.Level2}）")
                .ToList()
        };
    }

    public List<QuestAdvice> BuildQuestAdvices(
        ModConfig config,
        DayContextSnapshot dayCtx,
        List<OwnedItemRecord> ownedItems)
    {
        var list = new List<QuestAdvice>();

        foreach (Quest quest in Game1.player.questLog)
        {
            if (quest is null || quest.completed.Value)
                continue;

            string key = !string.IsNullOrWhiteSpace(quest.id.Value)
                ? quest.id.Value
                : quest.GetName();

            var advice = new QuestAdvice
            {
                Key = key,
                Title = string.IsNullOrWhiteSpace(quest.GetName()) ? "未命名任务" : quest.GetName(),
                Description = quest.GetDescription() ?? "",
                IsPinned = string.Equals(config.GetActivePinnedQuestKey(), key, StringComparison.OrdinalIgnoreCase)
            };

            string? rawItemId = null;
            string? targetNpcName = null;
            string? lostLocationInternal = null;
            bool lostItemFound = false;
            int requiredCount = 1;

            switch (quest)
            {
                case ItemDeliveryQuest delivery:
                    rawItemId = delivery.ItemId.Value;
                    targetNpcName = delivery.target.Value;
                    requiredCount = Math.Max(1, delivery.number.Value);
                    break;
                case LostItemQuest lost:
                    rawItemId = lost.ItemId.Value;
                    targetNpcName = lost.npcName.Value;
                    lostLocationInternal = lost.locationOfItem.Value;
                    lostItemFound = lost.itemFound.Value;
                    requiredCount = 1;
                    break;
                case FishingQuest fishing:
                    rawItemId = fishing.ItemId.Value;
                    targetNpcName = fishing.target.Value;
                    requiredCount = Math.Max(1, fishing.numberToFish.Value - fishing.numberFished.Value);
                    break;
                case ResourceCollectionQuest resource:
                    rawItemId = resource.ItemId.Value;
                    targetNpcName = resource.target.Value;
                    requiredCount = Math.Max(1, resource.number.Value - resource.numberCollected.Value);
                    break;
            }

            advice.RequiredCount = requiredCount;

            if (!string.IsNullOrWhiteSpace(rawItemId))
            {
                string bareId = GuideRepository.StripItemQualifier(rawItemId);
                advice.TargetItemId = bareId;
                var itemData = ItemRegistry.GetData(rawItemId) ?? ItemRegistry.GetData($"(O){bareId}");
                advice.TargetItemName = itemData?.DisplayName ?? bareId;
                advice.NeededForBundle = dayCtx.MissingBundleItemIds.Contains(bareId);
                PopulateInventoryHits(advice, bareId, ownedItems);
            }

            var storyGuide = _guide.FindQuestGuide(quest.id.Value, advice.Title);
            if (storyGuide is not null)
            {
                advice.HintLevel1 = lostItemFound
                    ? $"已经找到「{advice.TargetItemName}」了，找机会交给对方即可。"
                    : storyGuide.Level1;
                advice.HintLevel2 = storyGuide.Level2;
                advice.HintLevel3 = advice.NeededForBundle
                    ? $"社区中心献祭仍缺「{advice.TargetItemName}」，优先确认留样。{storyGuide.Level3}"
                    : storyGuide.Level3;
            }
            else if (!string.IsNullOrWhiteSpace(lostLocationInternal))
            {
                string locZh = LocationNameMapper.GetReadableName(lostLocationInternal);
                advice.HintLevel1 = lostItemFound
                    ? $"已经找到「{advice.TargetItemName}」，去交给目标村民即可。"
                    : $"这件失物大概落在了山谷某处屋外或房内，可以多留意「{locZh}」一带。";
                advice.HintLevel2 = $"失物所在地图：{locZh}。";
                advice.HintLevel3 = "";
            }
            else if (!string.IsNullOrWhiteSpace(advice.TargetItemId))
            {
                PopulateItemHints(advice, advice.TargetItemId);
            }
            else
            {
                string objective = quest.currentObjective?.Trim() ?? "";
                string desc = advice.Description.Trim();
                advice.HintLevel1 = !string.IsNullOrWhiteSpace(objective) ? objective : desc;
                advice.HintLevel2 = !string.IsNullOrWhiteSpace(desc) &&
                                    !string.Equals(desc, advice.HintLevel1, StringComparison.Ordinal)
                    ? desc
                    : "";
                advice.HintLevel3 = "";
            }

            if (!string.IsNullOrWhiteSpace(targetNpcName))
            {
                advice.TargetNpcInternalName = targetNpcName;
                NPC? npc = Game1.getCharacterFromName(targetNpcName);
                advice.TargetNpcDisplayName = npc?.displayName ?? targetNpcName;
                if (npc is not null)
                {
                    var (areaL1, schedL2) = IndoorReachabilityScanner.BuildNpcScheduleInfo(npc);
                    advice.NpcAreaLevel1 = areaL1;
                    advice.NpcScheduleLevel2 = schedL2;
                }
            }

            list.Add(advice);
        }

        return list
            .OrderByDescending(q => q.IsPinned)
            .ThenByDescending(q => !string.IsNullOrWhiteSpace(q.TargetItemId))
            .ToList();
    }

    public string BuildNpcDebugReport(string npcQuery)
        => IndoorReachabilityScanner.BuildNpcDebugReport(npcQuery);

    private static void PopulateInventoryHits(QuestAdvice advice, string bareItemId, List<OwnedItemRecord> ownedItems)
    {
        var matches = ownedItems
            .Where(r => string.Equals(r.BareItemId, bareItemId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        advice.BackpackCount = matches.Where(m => m.IsInBackpack).Sum(m => m.Stack);
        advice.ChestHits = matches
            .Where(m => !m.IsInBackpack)
            .GroupBy(m => m.ContainerLabel)
            .Select(g => new StorageHit { LocationLabel = g.Key, Count = g.Sum(x => x.Stack) })
            .ToList();
    }

    private void PopulateItemHints(QuestAdvice advice, string bareItemId)
    {
        var guideItem = _guide.FindItemGuide(bareItemId, advice.TargetItemName);
        if (guideItem is not null)
        {
            advice.HintLevel1 = guideItem.Level1;
            advice.HintLevel2 = guideItem.Level2;
            advice.HintLevel3 = advice.NeededForBundle
                ? $"【献祭冲突提醒】社区中心仍缺「{advice.TargetItemName}」，建议优先献祭再交任务！{guideItem.Level3}"
                : guideItem.Level3;
            return;
        }

        var data = ItemRegistry.GetData($"(O){bareItemId}");
        string rawType = data?.ObjectType ?? "";
        if (string.Equals(rawType, "Fish", StringComparison.OrdinalIgnoreCase)
            && FishDataResolver.TryResolveFromGameData(bareItemId, advice.TargetItemName, out string fishL1, out string fishL2))
        {
            advice.HintLevel1 = fishL1;
            advice.HintLevel2 = fishL2;
            advice.HintLevel3 = advice.NeededForBundle
                ? $"社区中心目前仍缺「{advice.TargetItemName}」，建议先确认是否留一份给献祭。"
                : "";
            return;
        }

        advice.HintLevel1 = rawType switch
        {
            "Fish" => $"「{advice.TargetItemName}」是一种鱼类，留意对应季节与水域下竿。",
            "Minerals" or "Arch" => $"「{advice.TargetItemName}」常见于矿井岩层、晶球或野外蚯蚓点。",
            "Cooking" => $"「{advice.TargetItemName}」是料理，可在升级农舍厨房制作或留意餐吧。",
            _ => $"目标物品为「{advice.TargetItemName}」，可留意商店、农场产出或野外采集。"
        };
        advice.HintLevel2 = !string.IsNullOrWhiteSpace(data?.Description) &&
                            !string.Equals(data.Description.Trim(), advice.HintLevel1, StringComparison.Ordinal)
            ? $"{advice.TargetItemName}：{data.Description.Trim()}"
            : "";
        advice.HintLevel3 = advice.NeededForBundle
            ? $"社区中心目前仍缺「{advice.TargetItemName}」，建议先确认是否留一份给献祭。"
            : "";
    }
}
