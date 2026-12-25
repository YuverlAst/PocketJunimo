using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;

namespace PocketJunimo.Core;

public sealed class OwnedItemRecord
{
    public Item Item { get; init; } = null!;
    public string BareItemId { get; init; } = "";
    public string QualifiedItemId { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public int Stack { get; init; }
    public int Quality { get; init; }
    public bool IsInBackpack { get; init; }
    public string ContainerLabel { get; init; } = "";
    public Chest? SourceChest { get; init; }
    public GameLocation? SourceLocation { get; init; }
}

/// <summary>
/// 扫描玩家背包与全图所有玩家箱子/冰箱库存。
/// </summary>
public static class InventoryScanner
{
    public static List<OwnedItemRecord> ScanAllOwnedItems()
    {
        var results = new List<OwnedItemRecord>();

        // 1. 背包
        foreach (Item? item in Game1.player.Items)
        {
            if (item is null || item.Stack <= 0)
                continue;

            results.Add(new OwnedItemRecord
            {
                Item = item,
                BareItemId = Knowledge.GuideRepository.StripItemQualifier(item.ItemId),
                QualifiedItemId = item.QualifiedItemId,
                DisplayName = item.DisplayName,
                Stack = item.Stack,
                Quality = item is StardewValley.Object obj ? obj.Quality : 0,
                IsInBackpack = true,
                ContainerLabel = "背包",
                SourceChest = null
            });
        }

        // 2. 全图所有位置（含农场小屋/鸡舍/畜棚室内）的箱子与冰箱（单个地图/容器异常隔离，防止联机半加载地图阻塞手机打开）
        Utility.ForEachLocation(location =>
        {
            if (location is null)
                return true;

            try
            {
                string locLabel = LocationNameMapper.GetReadableName(location.Name, location);

                if (location is Cabin cabin && cabin.fridge.Value is not null)
                {
                    string? ownerName = cabin.owner?.Name;
                    string fridgeLabel = string.IsNullOrWhiteSpace(ownerName) ? $"{locLabel}冰箱" : $"{ownerName}小屋冰箱";
                    CollectChestItems(results, cabin.fridge.Value, fridgeLabel, location);
                }
                else if (location is FarmHouse house && house.fridge.Value is not null)
                {
                    CollectChestItems(results, house.fridge.Value, "农舍冰箱", location);
                }
                else if (location is IslandFarmHouse islandHouse && islandHouse.fridge.Value is not null)
                {
                    CollectChestItems(results, islandHouse.fridge.Value, "姜岛冰箱", location);
                }

                int chestIndex = 0;
                foreach (var pair in location.Objects.Pairs)
                {
                    if (pair.Value is Chest chest && chest.playerChest.Value)
                    {
                        chestIndex++;
                        string chestLabel = chestIndex == 1
                            ? $"{locLabel}箱子"
                            : $"{locLabel}箱子#{chestIndex}";
                        CollectChestItems(results, chest, chestLabel, location);
                    }
                }
            }
            catch (Exception)
            {
                // 忽略联机远端未同步或异常第三方地图容器，避免阻断全图扫描
            }

            return true;
        }, includeInteriors: true, includeGenerated: false);

        return results;
    }

    private static void CollectChestItems(List<OwnedItemRecord> results, Chest chest, string containerLabel, GameLocation location)
    {
        try
        {
            var items = chest.GetItemsForPlayer(Game1.player.UniqueMultiplayerID);
            if (items is null)
                return;

            foreach (Item? item in items)
            {
                if (item is null || item.Stack <= 0)
                    continue;

                results.Add(new OwnedItemRecord
                {
                    Item = item,
                    BareItemId = Knowledge.GuideRepository.StripItemQualifier(item.ItemId),
                    QualifiedItemId = item.QualifiedItemId,
                    DisplayName = item.DisplayName,
                    Stack = item.Stack,
                    Quality = item is StardewValley.Object obj ? obj.Quality : 0,
                    IsInBackpack = false,
                    ContainerLabel = containerLabel,
                    SourceChest = chest,
                    SourceLocation = location
                });
            }
        }
        catch (Exception)
        {
            // 单个箱子读取异常时跳过，不影响其他容器
        }
    }
}
