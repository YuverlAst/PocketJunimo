using StardewValley;

namespace PocketJunimo.Core;

public static class LocationNameMapper
{
    private static readonly Dictionary<string, string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Farm"] = "农场",
        ["FarmHouse"] = "农舍",
        ["FarmCave"] = "农场山洞",
        ["Greenhouse"] = "温室",
        ["Town"] = "鹈鹕镇广场",
        ["SeedShop"] = "皮埃尔杂货店",
        ["Saloon"] = "星之果实餐吧",
        ["Blacksmith"] = "铁匠铺",
        ["Hospital"] = "哈维诊所",
        ["HarveyRoom"] = "诊所楼上",
        ["ScienceHouse"] = "木匠罗宾家",
        ["SebastianRoom"] = "塞巴斯蒂安地下室",
        ["Mountain"] = "山区/矿井外",
        ["Mine"] = "矿井入口",
        ["AdventurerGuild"] = "探险家公会",
        ["Forest"] = "煤矿森林",
        ["AnimalShop"] = "玛妮牧场",
        ["LeahHouse"] = "莉亚小屋",
        ["WizardHouse"] = "法师塔",
        ["Woods"] = "秘密森林",
        ["Beach"] = "海滩",
        ["FishShop"] = "威利鱼店",
        ["ElliottHouse"] = "艾利欧特小屋",
        ["HaleyHouse"] = "海莉与艾米丽家",
        ["SamHouse"] = "山姆家",
        ["JoshHouse"] = "亚历克斯家",
        ["ManorHouse"] = "镇长庄园",
        ["Trailer"] = "潘姆与潘妮家",
        ["Trailer_Big"] = "潘姆新家",
        ["ArchaeologyHouse"] = "博物馆",
        ["JojaMart"] = "Joja 超市",
        ["CommunityCenter"] = "社区中心",
        ["BusStop"] = "巴士站",
        ["Backwoods"] = "后山小路",
        ["Railroad"] = "铁路/温泉外",
        ["BathHouse_Entry"] = "温泉",
        ["BathHouse_Pool"] = "温泉浴池",
        ["Desert"] = "卡利科沙漠",
        ["SandyHouse"] = "绿洲商店",
        ["SkullCave"] = "头骨山洞",
        ["Sewer"] = "下水道",
        ["BugLand"] = "突变虫穴",
        ["WitchSwamp"] = "女巫沼泽",
        ["Submarine"] = "夜市潜艇",
        ["BeachNightMarket"] = "夜市海滩",
        ["IslandSouth"] = "姜岛南部",
        ["IslandWest"] = "姜岛西部",
        ["IslandNorth"] = "姜岛北部",
        ["IslandSouthEast"] = "姜岛东南",
        ["IslandSouthEastCave"] = "海盗湾",
        ["Caldera"] = "火山口",
        ["Tent"] = "莱纳斯帐篷",
        ["Sunroom"] = "卡洛琳温室"
    };

    public static string GetReadableName(string? internalName, GameLocation? location = null)
    {
        if (!string.IsNullOrWhiteSpace(internalName))
        {
            if (KnownNames.TryGetValue(internalName, out string? zh))
                return zh;

            if (internalName.StartsWith("UndergroundMine", StringComparison.OrdinalIgnoreCase))
                return "矿井内";

            if (internalName.StartsWith("Shed", StringComparison.OrdinalIgnoreCase) ||
                internalName.StartsWith("Big Shed", StringComparison.OrdinalIgnoreCase))
                return "农舍小屋";

            if (internalName.StartsWith("Coop", StringComparison.OrdinalIgnoreCase))
                return "鸡舍";

            if (internalName.StartsWith("Barn", StringComparison.OrdinalIgnoreCase))
                return "畜棚";
        }

        if (location is null && !string.IsNullOrWhiteSpace(internalName))
        {
            try
            {
                location = Game1.getLocationFromName(internalName);
            }
            catch
            {
                location = null;
            }
        }

        if (location is not null && !string.IsNullOrWhiteSpace(location.DisplayName))
            return location.DisplayName;

        if (string.IsNullOrWhiteSpace(internalName))
            return "未知地点";

        // 兜底清洗 Mod 自定义内部名（如 Custom_BlueMoonVineyard -> BlueMoonVineyard），避免直接露出一长串前缀
        return internalName.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase)
            ? internalName.Substring("Custom_".Length)
            : internalName;
    }
}
