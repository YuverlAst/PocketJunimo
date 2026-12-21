namespace PocketJunimo.Core;

/// <summary>
/// 室内卧室门定义（位置、门禁归属 NPC 与当前对玩家是否上锁）。
/// </summary>
public sealed record BedroomDoorSpec(
    int X,
    int Y,
    IReadOnlyList<string> OwnerNpcNames,
    string OwnerDisplayLabel,
    bool IsLocked);

/// <summary>
/// 某块室内瓦片所属的私人卧室信息（区分是谁的卧室以及当前是否不可进）。
/// </summary>
public sealed record BedroomTileInfo(
    IReadOnlyList<string> OwnerNpcNames,
    string OwnerDisplayLabel,
    bool IsLocked);

/// <summary>
/// 基于「不锁门 vs 锁门」差分 BFS 的室内卧室门禁检测器（纯算法，零游戏依赖，支持单元测试与全地图 Mod）。
/// 原理：若从室内入口出发，开启某扇 Door 瓦片能走到目标点（或其相邻地板），但锁上该门后无法到达，
/// 则数学上必然说明目标点位于该锁门后的私人卧室中；同时可按门归属精确区分「谁的卧室」。
/// </summary>
public static class IndoorBedroomReachability
{
    /// <summary>
    /// 判断瓦片 Action 属性是否为室内门（包括无锁普通门 "Door" 与带好感门禁的 "Door Abigail"）。
    /// </summary>
    public static bool IsInteriorDoorAction(string? tileActionProperty)
    {
        if (string.IsNullOrWhiteSpace(tileActionProperty))
            return false;

        string[] parts = tileActionProperty.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 1 && parts[0].Equals("Door", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 解析星露谷地图 Buildings 层瓦片的 Action 属性（如 "Door Abigail" 或 "Door Robin Demetrius"），
    /// 返回需要好感度的 NPC 内部名列表；如果不是带好感门禁的卧室门则返回空列表。
    /// </summary>
    public static List<string> ParseDoorOwnerNpcNames(string? tileActionProperty)
    {
        var owners = new List<string>();
        if (string.IsNullOrWhiteSpace(tileActionProperty))
            return owners;

        string[] parts = tileActionProperty.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return owners;

        if (!parts[0].Equals("Door", StringComparison.OrdinalIgnoreCase))
            return owners;

        for (int i = 1; i < parts.Length; i++)
        {
            string token = parts[i].Trim();
            if (!string.IsNullOrWhiteSpace(token))
                owners.Add(token);
        }

        return owners;
    }

    /// <summary>
    /// 使用差分 BFS 判定目标坐标 (targetX, targetY) 是否被当前锁着的卧室门隔离。
    /// - walkableBase[x, y]：基础可通行地板（含所有普通门与卧室门位置）。
    /// - lockedDoorMask[x, y]：对当前玩家锁着的卧室门位置。
    /// - entryPoints：室内地图入口坐标（如 Warp 出口格）。
    /// </summary>
    public static bool IsTileBehindLockedDoor(
        bool[,] walkableBase,
        bool[,] lockedDoorMask,
        IReadOnlyList<(int X, int Y)> entryPoints,
        int targetX,
        int targetY)
    {
        int width = walkableBase.GetLength(0);
        int height = walkableBase.GetLength(1);
        if (width <= 0 || height <= 0 || entryPoints.Count == 0)
            return false;

        bool hasAnyLockedDoor = false;
        for (int x = 0; x < width && !hasAnyLockedDoor; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (lockedDoorMask[x, y])
                {
                    hasAnyLockedDoor = true;
                    break;
                }
            }
        }
        if (!hasAnyLockedDoor)
            return false;

        var reachableUnlocked = RunBfs(walkableBase, null, entryPoints);
        var reachableLocked = RunBfs(walkableBase, lockedDoorMask, entryPoints);

        return IsPointOrAdjacentReachable(reachableUnlocked, targetX, targetY)
            && !IsPointOrAdjacentReachable(reachableLocked, targetX, targetY);
    }

    /// <summary>
    /// 预计算同一张室内地图的可达矩阵与卧室归属图，避免对同图多个 NPC/日程重复 BFS。
    /// </summary>
    public sealed class PrecomputedMapReachability
    {
        private sealed record BedroomGroup(
            IReadOnlyList<string> OwnerNpcNames,
            string OwnerDisplayLabel,
            bool IsLocked,
            List<(int X, int Y)> DoorTiles);

        private readonly bool[,] _reachableUnlocked;
        private readonly bool[,] _reachableLocked;
        private readonly bool[,] _reachablePublic;
        private readonly int[,] _roomGroupIndex;
        private readonly List<BedroomGroup> _groups;
        private readonly bool _hasLockedDoors;
        private readonly bool _hasBedrooms;

        public PrecomputedMapReachability(
            bool[,] walkableBase,
            bool[,] lockedDoorMask,
            IReadOnlyList<(int X, int Y)> entryPoints,
            bool hasLockedDoors)
        {
            _hasLockedDoors = hasLockedDoors && entryPoints.Count > 0;
            _hasBedrooms = false;
            _groups = new List<BedroomGroup>();
            _reachablePublic = new bool[0, 0];
            _roomGroupIndex = new int[0, 0];
            if (_hasLockedDoors)
            {
                _reachableUnlocked = RunBfs(walkableBase, null, entryPoints);
                _reachableLocked = RunBfs(walkableBase, lockedDoorMask, entryPoints);
            }
            else
            {
                _reachableUnlocked = new bool[0, 0];
                _reachableLocked = new bool[0, 0];
            }
        }

        public PrecomputedMapReachability(
            bool[,] walkableBase,
            IReadOnlyList<BedroomDoorSpec> bedroomDoors,
            IReadOnlyList<(int X, int Y)> entryPoints)
        {
            int width = walkableBase.GetLength(0);
            int height = walkableBase.GetLength(1);
            _groups = new List<BedroomGroup>();

            if (width <= 0 || height <= 0 || bedroomDoors.Count == 0 || entryPoints.Count == 0)
            {
                _hasBedrooms = false;
                _hasLockedDoors = false;
                _reachableUnlocked = new bool[0, 0];
                _reachableLocked = new bool[0, 0];
                _reachablePublic = new bool[0, 0];
                _roomGroupIndex = new int[0, 0];
                return;
            }

            var allBedroomDoorsMask = new bool[width, height];
            var lockedDoorMask = new bool[width, height];
            var doorGroupMap = new int[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    doorGroupMap[x, y] = -1;

            var groupIndexByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            bool anyLocked = false;

            foreach (var door in bedroomDoors)
            {
                if (door.X < 0 || door.Y < 0 || door.X >= width || door.Y >= height)
                    continue;
                if (door.OwnerNpcNames is null || door.OwnerNpcNames.Count == 0)
                    continue;

                string key = string.Join(",", door.OwnerNpcNames
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
                if (string.IsNullOrWhiteSpace(key))
                    continue;

                if (!groupIndexByKey.TryGetValue(key, out int gIdx))
                {
                    gIdx = _groups.Count;
                    groupIndexByKey[key] = gIdx;
                    string label = string.IsNullOrWhiteSpace(door.OwnerDisplayLabel)
                        ? "卧室"
                        : door.OwnerDisplayLabel.Trim();
                    _groups.Add(new BedroomGroup(door.OwnerNpcNames, label, door.IsLocked, new List<(int, int)>()));
                }
                else if (door.IsLocked && !_groups[gIdx].IsLocked)
                {
                    _groups[gIdx] = _groups[gIdx] with { IsLocked = true };
                }

                _groups[gIdx].DoorTiles.Add((door.X, door.Y));
                allBedroomDoorsMask[door.X, door.Y] = true;
                doorGroupMap[door.X, door.Y] = gIdx;
                if (door.IsLocked)
                {
                    lockedDoorMask[door.X, door.Y] = true;
                    anyLocked = true;
                }
            }

            if (_groups.Count == 0)
            {
                _hasBedrooms = false;
                _hasLockedDoors = false;
                _reachableUnlocked = new bool[0, 0];
                _reachableLocked = new bool[0, 0];
                _reachablePublic = new bool[0, 0];
                _roomGroupIndex = new int[0, 0];
                return;
            }

            _hasBedrooms = true;
            _hasLockedDoors = anyLocked;
            _reachableUnlocked = RunBfs(walkableBase, null, entryPoints);
            _reachablePublic = RunBfs(walkableBase, allBedroomDoorsMask, entryPoints);
            _reachableLocked = anyLocked ? RunBfs(walkableBase, lockedDoorMask, entryPoints) : _reachableUnlocked;

            _roomGroupIndex = new int[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    _roomGroupIndex[x, y] = -1;

            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            for (int g = 0; g < _groups.Count; g++)
            {
                var visited = new bool[width, height];
                var queue = new Queue<(int X, int Y)>();

                foreach (var (doorX, doorY) in _groups[g].DoorTiles)
                {
                    if (!walkableBase[doorX, doorY])
                        continue;
                    visited[doorX, doorY] = true;
                    queue.Enqueue((doorX, doorY));
                    if (!_reachablePublic[doorX, doorY])
                        _roomGroupIndex[doorX, doorY] = g;
                }

                while (queue.Count > 0)
                {
                    var (cx, cy) = queue.Dequeue();
                    for (int i = 0; i < 4; i++)
                    {
                        int nx = cx + dx[i];
                        int ny = cy + dy[i];
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                            continue;
                        if (visited[nx, ny] || !walkableBase[nx, ny])
                            continue;
                        // 绝不回流到公共大厅
                        if (_reachablePublic[nx, ny])
                            continue;
                        // 不跨入属于其他卧室组的门
                        if (doorGroupMap[nx, ny] >= 0 && doorGroupMap[nx, ny] != g)
                            continue;

                        visited[nx, ny] = true;
                        if (_roomGroupIndex[nx, ny] < 0)
                            _roomGroupIndex[nx, ny] = g;
                        queue.Enqueue((nx, ny));
                    }
                }
            }
        }

        public bool IsBehindLockedDoor(int tileX, int tileY)
        {
            if (!_hasLockedDoors)
                return false;

            return IsPointOrAdjacentReachable(_reachableUnlocked, tileX, tileY)
                && !IsPointOrAdjacentReachable(_reachableLocked, tileX, tileY);
        }

        /// <summary>
        /// 返回目标瓦片所属的卧室归属与门禁状态；若位于公共大厅或不可达则返回 null。
        /// </summary>
        public BedroomTileInfo? GetBedroomInfo(int tileX, int tileY)
        {
            if (!_hasBedrooms)
                return null;

            if (!IsPointOrAdjacentReachable(_reachableUnlocked, tileX, tileY))
                return null;

            if (IsPointOrAdjacentReachable(_reachablePublic, tileX, tileY))
                return null;

            int g = GetPointOrAdjacentGroupIndex(_roomGroupIndex, tileX, tileY);
            if (g < 0 || g >= _groups.Count)
                return null;

            bool isLocked = _groups[g].IsLocked
                || (_hasLockedDoors && !IsPointOrAdjacentReachable(_reachableLocked, tileX, tileY));
            return new BedroomTileInfo(_groups[g].OwnerNpcNames, _groups[g].OwnerDisplayLabel, isLocked);
        }

        private static int GetPointOrAdjacentGroupIndex(int[,] roomGroupIndex, int x, int y)
        {
            int width = roomGroupIndex.GetLength(0);
            int height = roomGroupIndex.GetLength(1);
            if (width == 0 || height == 0)
                return -1;

            if (x >= 0 && y >= 0 && x < width && y < height && roomGroupIndex[x, y] >= 0)
                return roomGroupIndex[x, y];

            int[] dx = { 0, 0, -1, 1 };
            int[] dy = { -1, 1, 0, 0 };
            for (int i = 0; i < 4; i++)
            {
                int nx = x + dx[i];
                int ny = y + dy[i];
                if (nx >= 0 && ny >= 0 && nx < width && ny < height && roomGroupIndex[nx, ny] >= 0)
                    return roomGroupIndex[nx, ny];
            }

            return -1;
        }
    }

    private static bool[,] RunBfs(
        bool[,] walkableBase,
        bool[,]? blockedMask,
        IReadOnlyList<(int X, int Y)> entryPoints)
    {
        int width = walkableBase.GetLength(0);
        int height = walkableBase.GetLength(1);
        var visited = new bool[width, height];
        var queue = new Queue<(int X, int Y)>();

        void TryEnqueue(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return;
            if (visited[x, y] || !walkableBase[x, y])
                return;
            if (blockedMask is not null && blockedMask[x, y])
                return;
            visited[x, y] = true;
            queue.Enqueue((x, y));
        }

        foreach (var (ex, ey) in entryPoints)
        {
            TryEnqueue(ex, ey);
            // 入口 Warp 格有时贴着墙边，顺带把其上下左右 1 格地板作为种子
            TryEnqueue(ex, ey - 1);
            TryEnqueue(ex, ey + 1);
            TryEnqueue(ex - 1, ey);
            TryEnqueue(ex + 1, ey);
        }

        while (queue.Count > 0)
        {
            var (cx, cy) = queue.Dequeue();
            TryEnqueue(cx + 1, cy);
            TryEnqueue(cx - 1, cy);
            TryEnqueue(cx, cy + 1);
            TryEnqueue(cx, cy - 1);
        }

        return visited;
    }

    private static bool IsPointOrAdjacentReachable(bool[,] visited, int x, int y)
    {
        int width = visited.GetLength(0);
        int height = visited.GetLength(1);
        if (width == 0 || height == 0)
            return false;

        if (x >= 0 && y >= 0 && x < width && y < height && visited[x, y])
            return true;

        // NPC 站在床/桌子/游戏机瓷砖上时，该瓷砖本身可能被标记为家具障碍，检查周围 1 格站位地板
        int[] dx = { 0, 0, -1, 1 };
        int[] dy = { -1, 1, 0, 0 };
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dx[i];
            int ny = y + dy[i];
            if (nx >= 0 && ny >= 0 && nx < width && ny < height && visited[nx, ny])
                return true;
        }

        return false;
    }
}
