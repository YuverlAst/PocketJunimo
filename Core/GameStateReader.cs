using PelicanPocket.Config;
using PelicanPocket.Knowledge;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Quests;

namespace PelicanPocket.Core;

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
            DailyLuck = Game1.player.DailyLuck,
            IsFestivalToday = isFestivalToday,
            FestivalName = festivalName,
            IsBooksellerToday = isBooksellerToday,
            IsTravelingCartToday = day % 7 == 5 || day % 7 == 0,
            Money = Game1.player.Money,
            Stamina = (int)Math.Round(Game1.player.Stamina),
            MaxStamina = Game1.player.MaxStamina,
            FreeInventorySlots = freeSlots,
            CurrentLocationInternalName = Game1.player.currentLocation?.Name ?? "Farm",
            CurrentLocationName = LocationNameMapper.GetReadableName(
                Game1.player.currentLocation?.Name,
                Game1.player.currentLocation),
            HasHorse = hasHorse,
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

    public List<NpcProfile> BuildNpcProfiles(ModConfig config, List<OwnedItemRecord> ownedItems)
    {
        var profiles = new List<NpcProfile>();

        // 预先按物品去重，避免同一个堆叠物品对每个 NPC 重复算多次
        var groupedOwned = ownedItems
            .GroupBy(r => (r.QualifiedItemId, r.IsInBackpack, r.ContainerLabel))
            .Select(g => new OwnedItemRecord
            {
                Item = g.First().Item,
                BareItemId = g.First().BareItemId,
                QualifiedItemId = g.First().QualifiedItemId,
                DisplayName = g.First().DisplayName,
                Stack = g.Sum(x => x.Stack),
                IsInBackpack = g.First().IsInBackpack,
                ContainerLabel = g.First().ContainerLabel
            })
            .ToList();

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
            bool canGiftToday = true;
            if (Game1.player.friendshipData.TryGetValue(npc.Name, out Friendship? fs) && fs is not null)
            {
                canGiftToday = fs.GiftsToday == 0 && (isBirthday || fs.GiftsThisWeek < 2);
            }
            var (schedL1, schedL2) = BuildNpcScheduleInfo(npc);
            string nextWindow = BuildUpcomingScheduleWindow(npc, Game1.timeOfDay);

            var profile = new NpcProfile
            {
                InternalName = npc.Name,
                DisplayName = string.IsNullOrWhiteSpace(npc.displayName) ? npc.Name : npc.displayName,
                IsTracked = isTracked,
                FriendshipHearts = hearts,
                IsBirthdayToday = isBirthday,
                CanGiftToday = canGiftToday,
                CurrentLocationInternalName = npc.currentLocation?.Name ?? "",
                CurrentLocationName = LocationNameMapper.GetReadableName(npc.currentLocation?.Name, npc.currentLocation),
                NextScheduleWindow = nextWindow,
                ScheduleSummaryLevel1 = schedL1,
                ScheduleDetailLevel2 = schedL2
            };

            // 仅对已关注或今日生日或前排高频 NPC 做完整礼物扫描（也很快，但在关注时优先呈现）
            PopulateNpcGifts(profile, npc, groupedOwned);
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

        // 未收录在专项鱼类库时，自动根据游戏原生对象分类给出克制通用提示
        var data = ItemRegistry.GetData($"(O){bareItemId}");
        string rawType = data?.ObjectType ?? "";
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

    private static (string areaL1, string scheduleL2) BuildNpcScheduleInfo(NPC npc)
    {
        string currentLoc = LocationNameMapper.GetReadableName(npc.currentLocation?.Name, npc.currentLocation);
        if (npc.Schedule is null || npc.Schedule.Count == 0)
        {
            return ($"当前在「{currentLoc}」一带", $"当前在 {currentLoc}（今日无固定外出日程）");
        }

        var ordered = npc.Schedule.OrderBy(kv => kv.Key).ToList();
        var distinctAreas = ordered
            .Select(kv => LocationNameMapper.GetReadableName(kv.Value.targetLocationName))
            .Distinct()
            .Take(3)
            .ToList();

        string areaL1 = $"目前在「{currentLoc}」，今日常去：{string.Join(" / ", distinctAreas)}";
        string scheduleL2 = string.Join(" -> ", ordered.Select(kv =>
            $"{AdvisorRuleEngine.FormatTime(kv.Key)} {LocationNameMapper.GetReadableName(kv.Value.targetLocationName)}"));

        return (areaL1, scheduleL2);
    }

    private static string BuildUpcomingScheduleWindow(NPC npc, int currentTimeOfDay)
    {
        if (npc.Schedule is null || npc.Schedule.Count == 0)
            return "";

        var upcoming = npc.Schedule
            .Where(kv => kv.Key >= currentTimeOfDay)
            .OrderBy(kv => kv.Key)
            .Take(2)
            .Select(kv => $"{AdvisorRuleEngine.FormatTime(kv.Key)}去{LocationNameMapper.GetReadableName(kv.Value.targetLocationName)}")
            .ToList();

        return upcoming.Count > 0 ? string.Join(" -> ", upcoming) : "今日后续无移动";
    }

    private static void PopulateNpcGifts(NpcProfile profile, NPC npc, List<OwnedItemRecord> groupedOwned)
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

            var match = new GiftMatchItem
            {
                ItemId = rec.BareItemId,
                DisplayName = rec.DisplayName,
                IsLoved = taste == NPC.gift_taste_love,
                SourceLabel = rec.ContainerLabel,
                Count = rec.Stack
            };

            if (rec.IsInBackpack)
                profile.BackpackGifts.Add(match);
            else
                profile.StorageGifts.Add(match);
        }

        profile.BackpackGifts = profile.BackpackGifts
            .OrderByDescending(g => g.IsLoved)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCulture)
            .Take(8)
            .ToList();

        profile.StorageGifts = profile.StorageGifts
            .OrderByDescending(g => g.IsLoved)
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

    private static HashSet<string> ReadMissingCommunityCenterBundleItemIds()
    {
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter cc)
                return missing;

            var bundleData = Game1.netWorldState.Value.BundleData;
            foreach (var kv in bundleData)
            {
                // Key 格式："AreaName/BundleIndex"
                string[] keyParts = kv.Key.Split('/');
                if (keyParts.Length < 2 || !int.TryParse(keyParts[1], out int bundleIndex))
                    continue;

                if (!cc.bundles.TryGetValue(bundleIndex, out bool[]? slots))
                    continue;

                // Value 格式："Name/Reward/ItemId Count Quality ItemId Count Quality .../Color/..."
                string[] fields = kv.Value.Split('/');
                if (fields.Length < 3)
                    continue;

                string[] tokens = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int slotIdx = 0;
                for (int i = 0; i + 2 < tokens.Length; i += 3, slotIdx++)
                {
                    if (slotIdx < slots.Length && !slots[slotIdx])
                    {
                        string id = tokens[i];
                        if (!id.StartsWith("-", StringComparison.Ordinal))
                            missing.Add(GuideRepository.StripItemQualifier(id));
                    }
                }
            }
        }
        catch
        {
            // 献祭数据读取异常时不阻断主流程
        }

        return missing;
    }

    private static string Truncate(string text, int maxLen)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLen)
            return text;
        return text.Substring(0, maxLen) + "…";
    }
}
