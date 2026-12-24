using Microsoft.Xna.Framework;
using PocketJunimo.Config;
using PocketJunimo.Knowledge;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Pathfinding;
using StardewValley.Quests;

namespace PocketJunimo.Core;

/// <summary>
/// 读取 SMAPI/星露谷 1.6.15 实时游戏状态，组装每日简报、锁定任务与意向 NPC 档案。
/// </summary>
public sealed class GameStateReader
{
    private readonly GuideRepository _guide;

    public GameStateReader(GuideRepository guide)
    {
        _guide = guide ?? throw new ArgumentNullException(nameof(guide));
    }

    public DayContextSnapshot CaptureDayContext()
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
            UncompletedBoilerBundles = ReadUncompletedRoomBundleSummaries("Boiler Room"),
            UncompletedPantryBundles = ReadUncompletedRoomBundleSummaries("Pantry"),
            MissingBundleItemIds = ReadMissingCommunityCenterBundleItemIds(),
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
                IsPinned = string.Equals(config.PinnedQuestKey, key, StringComparison.OrdinalIgnoreCase)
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

            // 优先匹配结构化 1.6 剧情/信件任务攻略库（如镇长的短裤、罗宾斧子、黑莓篮子等）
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
                // 未收录在专项库中的寻物任务，也能直接从游戏内存读出失物地图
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
                // 纯文本/未收录任务：绝不重复抄写同一段描述，也绝不填充废话 L3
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
                    var (areaL1, schedL2) = BuildNpcScheduleInfo(npc);
                    advice.NpcAreaLevel1 = areaL1;
                    advice.NpcScheduleLevel2 = schedL2;
                }
            }

            list.Add(advice);
        }

        // 已锁定任务置顶
        return list
            .OrderByDescending(q => q.IsPinned)
            .ThenByDescending(q => !string.IsNullOrWhiteSpace(q.TargetItemId))
            .ToList();
    }

    public List<NpcProfile> BuildNpcProfiles(
        ModConfig config,
        List<OwnedItemRecord> ownedItems,
        DayContextSnapshot? dayCtx = null,
        IReadOnlyList<QuestAdvice>? activeQuests = null)
    {
        var profiles = new List<NpcProfile>();

        // 预先按物品去重，避免同一个堆叠物品对每个 NPC 重复算多次；同箱多星级时优先保留最高星级引用（送礼加成最高）
        var groupedOwned = ownedItems
            .GroupBy(r => (r.QualifiedItemId, r.IsInBackpack, r.ContainerLabel))
            .Select(g =>
            {
                var best = g.OrderByDescending(x => x.Quality).First();
                return new OwnedItemRecord
                {
                    Item = best.Item,
                    BareItemId = best.BareItemId,
                    QualifiedItemId = best.QualifiedItemId,
                    DisplayName = best.DisplayName,
                    Stack = g.Sum(x => x.Stack),
                    Quality = best.Quality,
                    IsInBackpack = best.IsInBackpack,
                    ContainerLabel = best.ContainerLabel,
                    SourceChest = best.SourceChest,
                    SourceLocation = best.SourceLocation
                };
            })
            .ToList();

        // 统计每件物品在全图（背包+全图箱子）的总存货，用于「贵重独苗」判定
        var totalOwnedByBareId = ownedItems
            .GroupBy(r => r.BareItemId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Stack), StringComparer.OrdinalIgnoreCase);

        var missingBundleIds = dayCtx?.MissingBundleItemIds ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var bundleRequiredByBareId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var req in ReadUncompletedBundleRequirements())
        {
            if (!bundleRequiredByBareId.TryGetValue(req.BareItemId, out int prev) || req.RequiredCount > prev)
                bundleRequiredByBareId[req.BareItemId] = req.RequiredCount;
        }

        var questRequiredByBareId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (activeQuests is not null)
        {
            foreach (var q in activeQuests)
            {
                if (!string.IsNullOrWhiteSpace(q.TargetItemId))
                {
                    int reqCount = Math.Max(1, q.RequiredCount);
                    if (!questRequiredByBareId.TryGetValue(q.TargetItemId, out int prev) || reqCount > prev)
                        questRequiredByBareId[q.TargetItemId] = reqCount;
                }
            }
        }

        var museum = Game1.getLocationFromName("ArchaeologyHouse") as LibraryMuseum;
        var cautionCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rec in groupedOwned)
        {
            if (cautionCache.ContainsKey(rec.QualifiedItemId))
                continue;

            int totalOwned = totalOwnedByBareId.TryGetValue(rec.BareItemId, out int total) ? total : rec.Stack;
            int basePrice = rec.Item is StardewValley.Object obj ? obj.Price : 0;
            bool isBook = rec.Item.HasContextTag("book_item")
                || rec.Item.Category == StardewValley.Object.booksCategory
                || rec.BareItemId.StartsWith("Book_", StringComparison.OrdinalIgnoreCase)
                || rec.BareItemId.StartsWith("SkillBook_", StringComparison.OrdinalIgnoreCase);

            bool neededForMuseum = false;
            if (museum is not null)
            {
                try
                {
                    neededForMuseum = museum.isItemSuitableForDonation(rec.Item);
                }
                catch
                {
                    neededForMuseum = false;
                }
            }

            bool neededForBundle = missingBundleIds.Contains(rec.BareItemId);
            int bundleReq = bundleRequiredByBareId.TryGetValue(rec.BareItemId, out int br) ? br : 1;
            bool neededForQuest = questRequiredByBareId.TryGetValue(rec.BareItemId, out int qr);
            cautionCache[rec.QualifiedItemId] = AdvisorRuleEngine.EvaluateGiftCaution(
                rec.BareItemId,
                totalOwned,
                basePrice,
                isBook,
                neededForBundle,
                neededForMuseum,
                neededForQuest,
                bundleReq,
                neededForQuest ? qr : 1);
        }

        string curSeason = dayCtx?.Season ?? Game1.currentSeason ?? "spring";
        int curDay = dayCtx?.DayOfMonth ?? Game1.dayOfMonth;
        int curTime = dayCtx?.TimeOfDay ?? Game1.timeOfDay;
        bool isRaining = dayCtx?.IsRaining ?? Game1.isRaining;
        var unlocks = CaptureWorldUnlockFlags();
        var mapReachCache = new Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability>(StringComparer.OrdinalIgnoreCase);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Utility.ForEachCharacter(npc =>
        {
            if (npc is null || !npc.IsVillager || !seen.Add(npc.Name))
                return true;

            if (!Game1.NPCGiftTastes.ContainsKey(npc.Name))
                return true;

            bool isTracked = config.IsNpcTracked(npc.Name);
            int hearts = Game1.player.getFriendshipHeartLevelForNPC(npc.Name);
            bool isBirthday = npc.isBirthday();
            int daysUntilBirthday = isBirthday
                ? 0
                : AdvisorRuleEngine.CalculateDaysUntilBirthday(curSeason, curDay, npc.Birthday_Season, npc.Birthday_Day);
            bool canGiftToday = true;
            bool talkedToToday = false;
            bool giftedToday = false;
            int giftsThisWeek = 0;
            if (Game1.player.friendshipData.TryGetValue(npc.Name, out Friendship? fs) && fs is not null)
            {
                giftsThisWeek = fs.GiftsThisWeek;
                talkedToToday = fs.TalkedToToday;
                giftedToday = fs.GiftsToday > 0;
                canGiftToday = fs.GiftsToday == 0 && (isBirthday || fs.GiftsThisWeek < 2);
            }
            var (schedL1, schedL2) = BuildNpcScheduleInfo(npc, mapReachCache);
            string nextWindow = BuildUpcomingScheduleWindow(npc, curTime, mapReachCache);
            var upcomingStops = ExtractUpcomingScheduleStops(npc, curTime, mapReachCache);
            var currentBedroom = GetTileBedroomInfo(npc.currentLocation?.Name, npc.TilePoint, mapReachCache);
            bool isCurrentlyInLockedBedroom = currentBedroom?.IsLocked == true;
            int? firstScheduleTimeToday = npc.Schedule is not null && npc.Schedule.Count > 0
                ? npc.Schedule.Keys.Min()
                : null;
            var meetability = LocationAccessEvaluator.EvaluateNpcMeetability(
                npc.currentLocation?.Name,
                curTime,
                curDay,
                isRaining,
                hearts,
                upcomingStops,
                unlocks,
                npcDefaultMap: npc.DefaultMap,
                firstScheduleTimeToday: firstScheduleTimeToday,
                isSleeping: npc.isSleeping.Value,
                isCurrentlyInLockedBedroom: isCurrentlyInLockedBedroom,
                lockedBedroomLabel: isCurrentlyInLockedBedroom ? currentBedroom!.OwnerDisplayLabel : null);

            string rawLocationName = LocationNameMapper.GetReadableName(npc.currentLocation?.Name, npc.currentLocation);
            string currentLocDisplay = FormatLocationWithBedroom(rawLocationName, currentBedroom);

            var profile = new NpcProfile
            {
                InternalName = npc.Name,
                DisplayName = string.IsNullOrWhiteSpace(npc.displayName) ? npc.Name : npc.displayName,
                IsTracked = isTracked,
                FriendshipHearts = hearts,
                IsBirthdayToday = isBirthday,
                DaysUntilBirthday = daysUntilBirthday,
                CanGiftToday = canGiftToday,
                TalkedToToday = talkedToToday,
                GiftedToday = giftedToday,
                GiftsThisWeek = giftsThisWeek,
                CurrentLocationInternalName = npc.currentLocation?.Name ?? "",
                CurrentLocationName = currentLocDisplay,
                CanMeetNow = meetability.CanMeetNow,
                AccessBlockReason = meetability.BlockReason,
                EarliestMeetHint = meetability.EarliestMeetHint,
                IsUnreachableToday = meetability.IsUnreachableToday,
                NextScheduleWindow = nextWindow,
                ScheduleSummaryLevel1 = schedL1,
                ScheduleDetailLevel2 = schedL2
            };

            // 仅对已关注或今日生日或前排高频 NPC 做完整礼物扫描（也很快，但在关注时优先呈现）
            PopulateNpcGifts(profile, npc, groupedOwned, cautionCache);
            profiles.Add(profile);
            return true;
        });

        return profiles
            .OrderByDescending(p => p.IsTracked)
            .ThenByDescending(p => p.IsBirthdayToday)
            .ThenByDescending(p => p.FriendshipHearts)
            .ThenBy(p => p.DisplayName, StringComparer.CurrentCulture)
            .ToList();
    }

    private void PopulateInventoryHits(QuestAdvice advice, string bareItemId, List<OwnedItemRecord> ownedItems)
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

        // 未收录在专项指南库时：鱼类直接读取 1.6 原生 Data/Fish + Data/Locations 获取真实水域/季节/时段/天气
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

        // 其他未收录物品按原生分类给出克制提示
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

    private static (string areaL1, string scheduleL2) BuildNpcScheduleInfo(
        NPC npc,
        Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability>? mapReachCache = null)
    {
        string currentLoc = LocationNameMapper.GetReadableName(npc.currentLocation?.Name, npc.currentLocation);
        var nowBedroom = mapReachCache is not null
            ? GetTileBedroomInfo(npc.currentLocation?.Name, npc.TilePoint, mapReachCache)
            : null;
        string currentLocDisplay = FormatLocationWithBedroom(currentLoc, nowBedroom);
        if (npc.Schedule is null || npc.Schedule.Count == 0)
        {
            return ($"当前在「{currentLocDisplay}」一带", $"当前在 {currentLocDisplay}（今日无固定外出日程）");
        }

        var ordered = npc.Schedule.OrderBy(kv => kv.Key).ToList();
        var distinctAreas = ordered
            .Select(kv => LocationNameMapper.GetReadableName(kv.Value.targetLocationName))
            .Distinct()
            .Take(3)
            .ToList();

        string areaL1 = $"目前在「{currentLocDisplay}」，今日常去：{string.Join(" / ", distinctAreas)}";
        var labeledStops = ordered.Select(kv =>
        {
            string locName = LocationNameMapper.GetReadableName(kv.Value.targetLocationName);
            var bedroom = mapReachCache is not null
                ? GetScheduleStopBedroomInfo(kv.Value, mapReachCache)
                : null;
            return (kv.Key, FormatLocationWithBedroom(locName, bedroom));
        });
        string scheduleL2 = AdvisorRuleEngine.FormatCompactSchedule(labeledStops);

        return (areaL1, scheduleL2);
    }

    private static string BuildUpcomingScheduleWindow(
        NPC npc,
        int currentTimeOfDay,
        Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability>? mapReachCache = null)
    {
        if (npc.Schedule is null || npc.Schedule.Count == 0)
            return "";

        var upcoming = new List<string>();
        string? prevLabel = null;
        foreach (var kv in npc.Schedule.Where(kv => kv.Key >= currentTimeOfDay).OrderBy(kv => kv.Key))
        {
            string locName = LocationNameMapper.GetReadableName(kv.Value.targetLocationName);
            var bedroom = mapReachCache is not null
                ? GetScheduleStopBedroomInfo(kv.Value, mapReachCache)
                : null;
            string label = FormatLocationWithBedroom(locName, bedroom);
            if (string.Equals(label, prevLabel, StringComparison.Ordinal))
                continue;
            prevLabel = label;
            upcoming.Add($"{AdvisorRuleEngine.FormatTime(kv.Key)}去{label}");
            if (upcoming.Count >= 2)
                break;
        }

        return upcoming.Count > 0 ? string.Join(" -> ", upcoming) : "今日后续无移动";
    }

    private static List<ScheduleStop> ExtractUpcomingScheduleStops(
        NPC npc,
        int currentTimeOfDay,
        Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability>? mapReachCache = null)
    {
        if (npc.Schedule is null || npc.Schedule.Count == 0)
            return new List<ScheduleStop>();

        return npc.Schedule
            .Where(kv => kv.Key >= currentTimeOfDay && kv.Value is not null)
            .OrderBy(kv => kv.Key)
            .Select(kv =>
            {
                string targetLoc = kv.Value.targetLocationName ?? "";
                var bedroom = mapReachCache is not null
                    ? GetScheduleStopBedroomInfo(kv.Value, mapReachCache)
                    : null;
                bool inLockedBedroom = bedroom?.IsLocked == true;
                return new ScheduleStop(
                    kv.Key,
                    targetLoc,
                    LocationNameMapper.GetReadableName(targetLoc),
                    inLockedBedroom);
            })
            .ToList();
    }

    private static string FormatLocationWithBedroom(string locDisplayName, BedroomTileInfo? bedroom)
    {
        if (bedroom is null)
            return locDisplayName;

        return bedroom.IsLocked
            ? $"{locDisplayName}({bedroom.OwnerDisplayLabel}·不可进)"
            : $"{locDisplayName}({bedroom.OwnerDisplayLabel})";
    }

    private static string FormatBedroomOwnerLabel(IReadOnlyList<string> ownerNpcNames)
    {
        var names = new List<string>();
        foreach (string internalName in ownerNpcNames)
        {
            if (string.IsNullOrWhiteSpace(internalName))
                continue;
            string? display = Game1.getCharacterFromName(internalName)?.displayName;
            string finalName = string.IsNullOrWhiteSpace(display) ? internalName.Trim() : display.Trim();
            if (!names.Contains(finalName, StringComparer.OrdinalIgnoreCase))
                names.Add(finalName);
        }

        return names.Count > 0 ? $"{string.Join("/", names)}卧室" : "卧室";
    }

    private static BedroomTileInfo? GetScheduleStopBedroomInfo(
        SchedulePathDescription stop,
        Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability> cache)
    {
        if (stop is null || string.IsNullOrWhiteSpace(stop.targetLocationName))
            return null;

        // 优先使用星露谷 1.6 原生 targetTile 字段（即使 route 为空或跨图也能精准拿到终点瓷砖）
        Point targetTile = stop.targetTile != Point.Zero
            ? stop.targetTile
            : (stop.route is { Count: > 0 } ? stop.route.Last() : Point.Zero);
        if (targetTile == Point.Zero)
            return null;

        return GetTileBedroomInfo(stop.targetLocationName, targetTile, cache);
    }

    private static BedroomTileInfo? GetTileBedroomInfo(
        string? locationInternalName,
        Point tile,
        Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability> cache)
    {
        if (string.IsNullOrWhiteSpace(locationInternalName))
            return null;

        try
        {
            if (!cache.TryGetValue(locationInternalName, out var reach))
            {
                reach = BuildMapReachability(locationInternalName);
                cache[locationInternalName] = reach;
            }
            return reach.GetBedroomInfo(tile.X, tile.Y);
        }
        catch
        {
            return null;
        }
    }

    private static IndoorBedroomReachability.PrecomputedMapReachability BuildMapReachability(string locationInternalName)
    {
        var empty = new IndoorBedroomReachability.PrecomputedMapReachability(new bool[0, 0], Array.Empty<BedroomDoorSpec>(), Array.Empty<(int, int)>());
        var location = Game1.getLocationFromName(locationInternalName);
        if (location?.Map is null || location.IsOutdoors)
            return empty;

        var backLayer = location.Map.GetLayer("Back");
        var buildingsLayer = location.Map.GetLayer("Buildings");
        if (backLayer is null || buildingsLayer is null)
            return empty;

        int w = backLayer.LayerWidth;
        int h = backLayer.LayerHeight;
        if (w <= 0 || h <= 0 || w > 120 || h > 120)
            return empty;

        var walkable = new bool[w, h];
        var bedroomDoors = new List<BedroomDoorSpec>();

        // 预先把 location.interiorDoors 里的门备份瓦片收集起来（运行时门若处于打开状态，Buildings 层瓦片会被临时移除，但 door.Tile 永久保留 Action）
        var interiorDoorActions = new Dictionary<Point, string>();
        try
        {
            foreach (var door in location.interiorDoors.Doors)
            {
                if (door?.Tile is not null && door.Tile.Properties.TryGetValue("Action", out var dAct) && !string.IsNullOrWhiteSpace(dAct?.ToString()))
                    interiorDoorActions[door.Position] = dAct.ToString();
            }
        }
        catch
        {
            // 兼容无门地图
        }

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                var bldTile = buildingsLayer.Tiles[x, y];
                string? action = null;
                if (bldTile is not null && bldTile.Properties.TryGetValue("Action", out var actProp))
                    action = actProp?.ToString();
                if (string.IsNullOrWhiteSpace(action) && interiorDoorActions.TryGetValue(new Point(x, y), out string? doorAct))
                    action = doorAct;
                if (string.IsNullOrWhiteSpace(action))
                    action = location.doesTileHaveProperty(x, y, "Action", "Buildings");

                if (IndoorBedroomReachability.IsInteriorDoorAction(action))
                {
                    // 无论是无锁普通门("Door"，如商店大厅通往客厅的门)还是卧室门("Door Abigail")，在开锁基线中都必须可通行！
                    walkable[x, y] = true;
                    if (y - 1 >= 0 && backLayer.Tiles[x, y - 1] is not null)
                        walkable[x, y - 1] = true;

                    var owners = IndoorBedroomReachability.ParseDoorOwnerNpcNames(action);
                    if (owners.Count > 0)
                    {
                        bool canOpen = owners.Any(name =>
                            Game1.player.getFriendshipHeartLevelForNPC(name) >= 2 ||
                            string.Equals(Game1.player.spouse, name, StringComparison.OrdinalIgnoreCase));
                        string ownerLabel = FormatBedroomOwnerLabel(owners);
                        bedroomDoors.Add(new BedroomDoorSpec(x, y, owners, ownerLabel, !canOpen));
                    }
                    continue;
                }

                // 普通无锁门（location.doors 里登记的室内门）也视为可通行通道
                if (location.doors.ContainsKey(new Point(x, y)))
                {
                    walkable[x, y] = true;
                    if (y - 1 >= 0 && backLayer.Tiles[x, y - 1] is not null)
                        walkable[x, y - 1] = true;
                    continue;
                }

                if (!walkable[x, y])
                {
                    bool hasBack = backLayer.Tiles[x, y] is not null;
                    bool hasBld = bldTile is not null;
                    bool isPassable = hasBld && (bldTile!.Properties.ContainsKey("Passable") || bldTile.TileIndexProperties.ContainsKey("Passable"));
                    walkable[x, y] = hasBack && (!hasBld || isPassable);
                }
            }
        }

        if (bedroomDoors.Count == 0)
            return empty;

        var entries = new List<(int X, int Y)>();
        foreach (var warp in location.warps)
        {
            var dest = Game1.getLocationFromName(warp.TargetName);
            if (dest is not null && dest.IsOutdoors)
            {
                // 只取第一个室外正门入口（避免把玛鲁卧室后门等私人出口误当成公共入口）
                entries.Add((warp.X, warp.Y));
                break;
            }
        }
        if (entries.Count == 0 && location.warps.Count > 0)
            entries.Add((location.warps[0].X, location.warps[0].Y));

        return new IndoorBedroomReachability.PrecomputedMapReachability(walkable, bedroomDoors, entries);
    }

    public string BuildNpcDebugReport(string npcQuery)
    {
        var npc = Game1.getCharacterFromName(npcQuery);
        if (npc is null)
            return $"未找到 NPC：{npcQuery}";

        var sb = new System.Text.StringBuilder();
        var cache = new Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability>(StringComparer.OrdinalIgnoreCase);
        int hearts = Game1.player.getFriendshipHeartLevelForNPC(npc.Name);
        string locName = npc.currentLocation?.Name ?? "(null)";
        var nowBedroom = GetTileBedroomInfo(locName, npc.TilePoint, cache);
        bool nowLocked = nowBedroom?.IsLocked == true;
        string nowRoomDesc = nowBedroom is null ? "public" : $"{nowBedroom.OwnerDisplayLabel}(locked={nowBedroom.IsLocked})";
        sb.AppendLine($"NPC={npc.Name}({npc.displayName}) hearts={hearts} DefaultMap={npc.DefaultMap} CurLoc={locName} Tile=({npc.TilePoint.X},{npc.TilePoint.Y}) Room={nowRoomDesc} NowInLockedBedroom={nowLocked}");

        if (npc.currentLocation is not null)
        {
            var loc = npc.currentLocation;
            var back = loc.Map?.GetLayer("Back");
            if (back is not null)
            {
                var foundDoors = new List<string>();
                for (int x = 0; x < back.LayerWidth; x++)
                {
                    for (int y = 0; y < back.LayerHeight; y++)
                    {
                        string? act = loc.doesTileHaveProperty(x, y, "Action", "Buildings");
                        if (!string.IsNullOrWhiteSpace(act) && act.Contains("Door", StringComparison.OrdinalIgnoreCase))
                            foundDoors.Add($"({x},{y})={act}");
                    }
                }
                sb.AppendLine($"DoorsIn[{locName}]: {(foundDoors.Count > 0 ? string.Join(", ", foundDoors) : "NONE")}");
            }
        }

        if (npc.Schedule is not null)
        {
            foreach (var kv in npc.Schedule.OrderBy(k => k.Key))
            {
                Point endTile = kv.Value.targetTile != Point.Zero
                    ? kv.Value.targetTile
                    : (kv.Value.route is { Count: > 0 } ? kv.Value.route.Last() : Point.Zero);
                var stopBedroom = GetScheduleStopBedroomInfo(kv.Value, cache);
                bool stopLocked = stopBedroom?.IsLocked == true;
                string stopRoomDesc = stopBedroom is null ? "public" : $"{stopBedroom.OwnerDisplayLabel}(locked={stopBedroom.IsLocked})";
                sb.AppendLine($"  {kv.Key} -> {kv.Value.targetLocationName} target=({kv.Value.targetTile.X},{kv.Value.targetTile.Y}) end=({endTile.X},{endTile.Y}) room={stopRoomDesc} inLockedBedroom={stopLocked}");
            }
        }

        return sb.ToString();
    }

    private static WorldUnlockFlags CaptureWorldUnlockFlags()
    {
        try
        {
            string? festVenue = null;
            int festStart = 0;
            if (Utility.isFestivalDay(Game1.dayOfMonth, Game1.season) &&
                DailyStrategyPlanner.TryGetFestivalInfo(Game1.currentSeason, Game1.dayOfMonth, out var festInfo))
            {
                festVenue = festInfo.VenueInternalName;
                festStart = festInfo.StartTime;
            }

            return new WorldUnlockFlags
            {
                HasTownKey = Game1.player.HasTownKey,
                IsCommunityCenterComplete = Game1.MasterPlayer.hasCompletedCommunityCenter(),
                HasRustyKey = Game1.player.hasRustyKey,
                HasBusUnlocked = Game1.MasterPlayer.mailReceived.Contains("ccVault"),
                HasIslandUnlocked = Game1.MasterPlayer.mailReceived.Contains("willyBoatFixed"),
                FestivalLockedVenue = festVenue,
                FestivalStartTime = festStart
            };
        }
        catch
        {
            return new WorldUnlockFlags();
        }
    }

    private static void PopulateNpcGifts(
        NpcProfile profile,
        NPC npc,
        List<OwnedItemRecord> groupedOwned,
        Dictionary<string, string> cautionCache)
    {
        var ownedBareIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rec in groupedOwned)
        {
            ownedBareIds.Add(rec.BareItemId);
            if (!rec.Item.canBeGivenAsGift())
                continue;

            int taste;
            try
            {
                taste = npc.getGiftTasteForThisItem(rec.Item);
            }
            catch
            {
                continue;
            }

            if (taste != NPC.gift_taste_love && taste != NPC.gift_taste_like)
                continue;

            string caution = cautionCache.TryGetValue(rec.QualifiedItemId, out string? c) ? c : "";
            var match = new GiftMatchItem
            {
                ItemId = rec.BareItemId,
                DisplayName = rec.DisplayName,
                IsLoved = taste == NPC.gift_taste_love,
                SourceLabel = rec.ContainerLabel,
                Count = rec.Stack,
                Quality = rec.Quality,
                CautionReason = caution,
                SourceChestRef = rec.SourceChest,
                SourceLocationRef = rec.SourceLocation,
                SourceItemRef = rec.Item
            };

            if (rec.IsInBackpack)
                profile.BackpackGifts.Add(match);
            else
                profile.StorageGifts.Add(match);
        }

        // 无冲突日常礼物优先，其次按慎送稀缺度（献祭/博物馆 < 任务 < 贵重独苗 < 技能书 < 稀有贵重）、最爱、星级排序
        profile.BackpackGifts = profile.BackpackGifts
            .OrderBy(g => AdvisorRuleEngine.GetCautionSeverity(g.CautionReason))
            .ThenByDescending(g => g.IsLoved)
            .ThenByDescending(g => g.Quality)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCulture)
            .Take(8)
            .ToList();

        profile.StorageGifts = profile.StorageGifts
            .OrderBy(g => AdvisorRuleEngine.GetCautionSeverity(g.CautionReason))
            .ThenByDescending(g => g.IsLoved)
            .ThenByDescending(g => g.Quality)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCulture)
            .Take(10)
            .ToList();

        // 解析暂无但 TA 最爱 / 喜欢的物品（供按需展开）
        if (Game1.NPCGiftTastes.TryGetValue(npc.Name, out string? tasteLine) && !string.IsNullOrWhiteSpace(tasteLine))
        {
            string[] fields = tasteLine.Split('/');
            if (fields.Length > 1)
                profile.UnownedLovedGifts = ParseGiftFieldNames(fields[1], ownedBareIds, limit: 8);
            if (fields.Length > 3)
                profile.UnownedLikedGifts = ParseGiftFieldNames(fields[3], ownedBareIds, limit: 6);
        }
    }

    private static List<string> ParseGiftFieldNames(string rawTokens, HashSet<string> ownedBareIds, int limit)
    {
        var names = new List<string>();
        foreach (string token in rawTokens.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            // 跳过负数分类 ID（如 -79 水果分类），仅展示具体物品名以免晦涩
            if (token.StartsWith("-", StringComparison.Ordinal))
                continue;

            string bareId = GuideRepository.StripItemQualifier(token);
            if (ownedBareIds.Contains(bareId))
                continue;

            var data = ItemRegistry.GetData(token) ?? ItemRegistry.GetData($"(O){bareId}");
            if (data is not null && !string.IsNullOrWhiteSpace(data.DisplayName))
            {
                if (!names.Contains(data.DisplayName))
                    names.Add(data.DisplayName);
                if (names.Count >= limit)
                    break;
            }
        }
        return names;
    }

    private static List<string> ReadUncompletedRoomBundleSummaries(string targetAreaRaw)
    {
        var list = new List<string>();
        try
        {
            if (Game1.MasterPlayer.hasCompletedCommunityCenter() || Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember"))
                return list;

            if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter cc)
                return list;

            var bundleData = Game1.netWorldState.Value.BundleData;
            foreach (var kv in bundleData)
            {
                string[] keyParts = kv.Key.Split('/');
                if (keyParts.Length < 2
                    || !keyParts[0].Trim().Equals(targetAreaRaw, StringComparison.OrdinalIgnoreCase)
                    || !int.TryParse(keyParts[1], out int bundleIndex))
                    continue;

                if (!cc.bundles.TryGetValue(bundleIndex, out bool[]? slots))
                    continue;

                string[] fields = kv.Value.Split('/');
                if (fields.Length < 3)
                    continue;

                string[] tokens = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int totalDefs = tokens.Length / 3;
                if (totalDefs <= 0)
                    continue;

                int requiredSlots = fields.Length >= 5 && int.TryParse(fields[4], out int req) && req > 0
                    ? req
                    : totalDefs;
                int completedSlots = slots.Count(s => s);
                if (completedSlots >= requiredSlots)
                    continue;

                string bundleName = fields.Length >= 7 && !string.IsNullOrWhiteSpace(fields[6])
                    ? fields[6].Trim()
                    : fields[0].Trim();
                int remain = requiredSlots - completedSlots;
                list.Add($"{bundleName}(差{remain}格)");
            }
        }
        catch
        {
            // 忽略异常
        }

        return list;
    }

    private static HashSet<string> ReadMissingCommunityCenterBundleItemIds()
    {
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var req in ReadUncompletedBundleRequirements())
            missing.Add(req.BareItemId);
        return missing;
    }

    public List<BundleExtractItem> BuildReadyBundleExtractItems(List<OwnedItemRecord> ownedItems)
    {
        var ready = new List<BundleExtractItem>();
        if (ownedItems is null || ownedItems.Count == 0)
            return ready;

        var requirements = ReadUncompletedBundleRequirements();
        if (requirements.Count == 0)
            return ready;

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var req in requirements)
        {
            string dedupKey = $"{req.BundleName}|{req.BareItemId}|{req.MinQuality}";
            if (!seenKeys.Add(dedupKey))
                continue;

            var matching = ownedItems
                .Where(o => string.Equals(o.BareItemId, req.BareItemId, StringComparison.OrdinalIgnoreCase)
                    && o.Quality >= req.MinQuality)
                .ToList();
            if (matching.Count == 0)
                continue;

            int inBackpack = matching.Where(m => m.IsInBackpack).Sum(m => m.Stack);
            var chestRecords = matching
                .Where(m => !m.IsInBackpack && m.SourceChest is not null && m.Item is not null && m.Stack > 0)
                .ToList();
            if (chestRecords.Count == 0)
                continue;

            var candidates = chestRecords
                .Select((r, idx) => new BundleExtractPlanner.CandidateStack(idx, r.Stack, r.Quality, r.ContainerLabel))
                .ToList();
            var picked = BundleExtractPlanner.SelectStacksForRequirement(
                req.RequiredCount,
                inBackpack,
                req.MinQuality,
                candidates);
            if (picked.Count == 0)
                continue;

            var firstRec = chestRecords[picked[0].Index];
            string displayName = !string.IsNullOrWhiteSpace(firstRec.DisplayName)
                ? firstRec.DisplayName
                : (ItemRegistry.GetData($"(O){req.BareItemId}")?.DisplayName ?? req.BareItemId);

            var item = new BundleExtractItem
            {
                AreaName = req.AreaNameZh,
                BundleName = req.BundleName,
                ItemId = req.BareItemId,
                DisplayName = displayName,
                RequiredCount = req.RequiredCount,
                InBackpackCount = inBackpack,
                MinQuality = req.MinQuality,
                SourceLabel = string.Join("+", picked.Select(p => p.SourceLabel).Distinct()),
                ChestStacks = picked.Select(p =>
                {
                    var rec = chestRecords[p.Index];
                    return new BundleChestStackRef
                    {
                        SourceLabel = rec.ContainerLabel,
                        Stack = rec.Stack,
                        Quality = rec.Quality,
                        SourceChestRef = rec.SourceChest,
                        SourceLocationRef = rec.SourceLocation,
                        SourceItemRef = rec.Item
                    };
                }).ToList()
            };
            ready.Add(item);
        }

        return ready;
    }

    public List<BundleExtractItem> BuildReadyMuseumExtractItems(List<OwnedItemRecord> ownedItems)
    {
        var ready = new List<BundleExtractItem>();
        if (ownedItems is null || ownedItems.Count == 0)
            return ready;

        if (Game1.getLocationFromName("ArchaeologyHouse") is not LibraryMuseum museum)
            return ready;

        foreach (var group in ownedItems
            .Where(o => !string.IsNullOrWhiteSpace(o.BareItemId) && o.Stack > 0)
            .GroupBy(o => o.BareItemId, StringComparer.OrdinalIgnoreCase))
        {
            // 背包里已经带着一件待捐品就无需从箱子重复提取
            if (group.Any(o => o.IsInBackpack))
                continue;

            var chestRecords = group
                .Where(o => !o.IsInBackpack && o.SourceChest is not null && o.Item is not null)
                .ToList();
            if (chestRecords.Count == 0)
                continue;

            bool suitable;
            try
            {
                suitable = museum.isItemSuitableForDonation(chestRecords[0].Item);
            }
            catch
            {
                suitable = false;
            }
            if (!suitable)
                continue;

            var candidates = chestRecords
                .Select((r, idx) => new BundleExtractPlanner.CandidateStack(idx, r.Stack, r.Quality, r.ContainerLabel))
                .ToList();
            var picked = BundleExtractPlanner.SelectStacksForRequirement(1, 0, 0, candidates);
            if (picked.Count == 0)
                continue;

            var firstRec = chestRecords[picked[0].Index];
            string displayName = !string.IsNullOrWhiteSpace(firstRec.DisplayName)
                ? firstRec.DisplayName
                : (ItemRegistry.GetData($"(O){group.Key}")?.DisplayName ?? group.Key);

            ready.Add(new BundleExtractItem
            {
                AreaName = "博物馆",
                BundleName = "未捐藏品",
                ItemId = group.Key,
                DisplayName = displayName,
                RequiredCount = 1,
                InBackpackCount = 0,
                MinQuality = 0,
                SourceLabel = firstRec.ContainerLabel,
                ChestStacks = new List<BundleChestStackRef>
                {
                    new()
                    {
                        SourceLabel = firstRec.ContainerLabel,
                        Stack = firstRec.Stack,
                        Quality = firstRec.Quality,
                        SourceChestRef = firstRec.SourceChest,
                        SourceLocationRef = firstRec.SourceLocation,
                        SourceItemRef = firstRec.Item
                    }
                }
            });
        }

        return ready
            .OrderBy(i => i.DisplayName, StringComparer.CurrentCulture)
            .ToList();
    }

    private static List<BundleExtractPlanner.BundleSlotRequirement> ReadUncompletedBundleRequirements()
    {
        var reqs = new List<BundleExtractPlanner.BundleSlotRequirement>();
        try
        {
            if (Game1.MasterPlayer.hasCompletedCommunityCenter() || Game1.MasterPlayer.hasOrWillReceiveMail("JojaMember"))
                return reqs;

            if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter cc)
                return reqs;

            var bundleData = Game1.netWorldState.Value.BundleData;
            foreach (var kv in bundleData)
            {
                string[] keyParts = kv.Key.Split('/');
                if (keyParts.Length < 2 || !int.TryParse(keyParts[1], out int bundleIndex))
                    continue;

                if (!cc.bundles.TryGetValue(bundleIndex, out bool[]? slots))
                    continue;

                reqs.AddRange(BundleExtractPlanner.ParseUncompletedBundleSlots(kv.Key, kv.Value, slots));
            }
        }
        catch
        {
            // 献祭数据读取异常时不阻断主流程
        }

        return reqs;
    }

    private static string Truncate(string text, int maxLen)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLen)
            return text;
        return text.Substring(0, maxLen) + "…";
    }
}
