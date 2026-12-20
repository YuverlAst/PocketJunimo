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

        // 2. 全图所有位置（含农场小屋/鸡舍/畜棚室内）的箱子与冰箱
        Utility.ForEachLocation(location =>
        {
            string locLabel = LocationNameMapper.GetReadableName(location.Name, location);

            if (location is FarmHouse house && house.fridge.Value is not null)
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

            return true;
        }, includeInteriors: true, includeGenerated: false);

        return results;
    }

    private static void CollectChestItems(List<OwnedItemRecord> results, Chest chest, string containerLabel, GameLocation location)
    {
        foreach (Item? item in chest.GetItemsForPlayer(Game1.player.UniqueMultiplayerID))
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
}
