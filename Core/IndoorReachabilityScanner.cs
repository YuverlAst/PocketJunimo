using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Pathfinding;

namespace PocketJunimo.Core;

/// <summary>
/// 室内地图瓦片扫描、卧室门禁可达性缓存、NPC 日程窗口解析与调试报告构建器。
/// </summary>
public static class IndoorReachabilityScanner
{
    public static (string areaL1, string scheduleL2) BuildNpcScheduleInfo(
        NPC npc,
        Dictionary<string, IndoorBedroomReachability.PrecomputedMapReachability>? mapReachCache = null)
    {
        string currentLoc = LocationNameMapper.GetReadableName(npc.currentLocation?.Name, npc.currentLocation);
        var nowBedroom = mapReachCache is not null
            ? GetTileBedroomInfo(npc.currentLocation?.Name, npc.TilePoint, mapReachCache)
            : null;
        string currentLocDisplay = FormatLocationWithBedroom(currentLoc, nowBedroom);
        if (npc.Schedule is null || npc.Schedule.Count == 0)
            return ($"当前在「{currentLocDisplay}」一带", $"当前在 {currentLocDisplay}（今日无固定外出日程）");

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

    public static string BuildUpcomingScheduleWindow(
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

    public static List<ScheduleStop> ExtractUpcomingScheduleStops(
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

    public static string FormatLocationWithBedroom(string locDisplayName, BedroomTileInfo? bedroom)
    {
        if (bedroom is null)
            return locDisplayName;

        return bedroom.IsLocked
            ? $"{locDisplayName}({bedroom.OwnerDisplayLabel}·不可进)"
            : $"{locDisplayName}({bedroom.OwnerDisplayLabel})";
    }

    public static BedroomTileInfo? GetTileBedroomInfo(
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

    public static string BuildNpcDebugReport(string npcQuery)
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
                    // 无论是无锁普通门("Door")还是卧室门("Door Abigail")，在开锁基线中都必须可通行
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
}
