using PocketJunimo.Config;
using PocketJunimo.Knowledge;
using StardewValley;

namespace PocketJunimo.Core;

/// <summary>
/// 全镇 NPC 档案、门禁可达性与礼物匹配构建器（复用单次快照中已扫描的献祭与博物馆结果）。
/// </summary>
public static class NpcProfileBuilder
{
    public static List<NpcProfile> BuildNpcProfiles(
        ModConfig config,
        List<OwnedItemRecord> ownedItems,
        DayContextSnapshot? dayCtx,
        IReadOnlyList<QuestAdvice>? activeQuests,
        IReadOnlyList<BundleExtractPlanner.BundleSlotRequirement> uncompletedBundleReqs,
        HashSet<string> museumSuitableBareIds)
    {
        var profiles = new List<NpcProfile>();

        // 预先按物品去重，避免同一个堆叠物品对每个 NPC 重复算多次；同箱多星级时优先保留最高星级引用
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
        var bundleRequiredByBareId = BundleAndMuseumScanner.BuildBundleRequiredCountMap(uncompletedBundleReqs);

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

            bool neededForMuseum = museumSuitableBareIds.Contains(rec.BareItemId);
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

            var (schedL1, schedL2) = IndoorReachabilityScanner.BuildNpcScheduleInfo(npc, mapReachCache);
            string nextWindow = IndoorReachabilityScanner.BuildUpcomingScheduleWindow(npc, curTime, mapReachCache);
            var upcomingStops = IndoorReachabilityScanner.ExtractUpcomingScheduleStops(npc, curTime, mapReachCache);
            var currentBedroom = IndoorReachabilityScanner.GetTileBedroomInfo(npc.currentLocation?.Name, npc.TilePoint, mapReachCache);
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
            string currentLocDisplay = IndoorReachabilityScanner.FormatLocationWithBedroom(rawLocationName, currentBedroom);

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
}
