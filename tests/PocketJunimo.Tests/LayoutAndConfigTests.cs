using System.Text.Json;
using PocketJunimo.Config;
using PocketJunimo.UI;
using Xunit;

namespace PocketJunimo.Tests;

/// <summary>
/// 防止回归的硬拦截测试：
/// 1) 杜绝中文大字号下任何文字越出卡片边框或互相重叠；
/// 2) 杜绝 SMAPI 手柄快捷键再误写成键盘 Y。
/// </summary>
public sealed class LayoutAndConfigTests
{
    private static string ThemeJsonPath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "assets", "theme.json"));

    /// <summary>模拟星露谷中文版 smallFont 的真实大字形尺寸（约 34px 高，全角汉字约 30px 宽）。</summary>
    private static TextBoxMetrics SimulateStardewChineseFont(string text, float scale)
    {
        float width = 0f;
        foreach (char ch in text)
        {
            width += ch > 127 ? 30f * scale : 16f * scale;
        }
        return new TextBoxMetrics(width, 34f * scale);
    }

    [Fact]
    public void ThemeJson_LoadsCleanlyWithSmallerFontAndComfortableSpacing()
    {
        Assert.True(File.Exists(ThemeJsonPath), $"缺少主题文件: {ThemeJsonPath}");
        string json = File.ReadAllText(ThemeJsonPath);
        var metrics = JsonSerializer.Deserialize<ThemeMetrics>(json);

        Assert.NotNull(metrics);
        Assert.InRange(metrics!.PanelWidth, 360, 560);
        Assert.InRange(metrics.PanelMaxHeight, 400, 720);
        Assert.InRange(metrics.BodyScale, 0.78f, 0.90f);
        Assert.InRange(metrics.CaptionScale, 0.70f, 0.82f);
        Assert.True(metrics.LineSpacing >= 4, "行间距应 >= 4px 以保证呼吸感");
        Assert.True(metrics.CardPaddingY >= 8, "卡片上下内边距应 >= 8px");
    }

    [Fact]
    public void CardLayoutEngine_NeverOverflowsOrOverlapsUnderChineseFontMetrics()
    {
        var metrics = JsonSerializer.Deserialize<ThemeMetrics>(File.ReadAllText(ThemeJsonPath))!;
        int cardW = 460;

        var spec = new CardSpec
        {
            HeaderTag = "今日倾向",
            Title = "这是一个刻意拉长的中文任务标题测试右侧按钮绝不撞车",
            ActionButtonLabel = "已锁定",
            FriendshipHearts = 4,
            BodyBlocks = new List<TextBlockSpec>
            {
                new() { Text = "今天运势很旺，照料完田地后非常适合进矿洞探险或开晶球。", Scale = metrics.BodyScale, ColorRole = "primary" },
                new() { Text = "详情 · 旅行货车（每周五、周日 6:00-20:00 煤矿森林）随机刷新稀有作物、鱼类与献祭物品。", Scale = metrics.BodyScale, ColorRole = "blue" },
                new() { Text = "策略 · 第一年献祭必逛，重点盯红叶卷心菜（或种子）、河豚、松露等容易卡进度的物品。", Scale = metrics.BodyScale, ColorRole = "green" }
            },
            FooterCaption = "点按收起至轻提示 (3/3)"
        };

        var layout = CardLayoutEngine.LayoutCard(spec, 20, 40, cardW, metrics, SimulateStardewChineseFont);

        // 1. 标题绝不撞右侧动作按钮
        Assert.NotNull(layout.ActionButtonBounds);
        Assert.True(
            layout.TitleBlock.Bounds.Right + 6 <= layout.ActionButtonBounds!.Value.X,
            $"标题右边界 {layout.TitleBlock.Bounds.Right} 撞上按钮左边界 {layout.ActionButtonBounds.Value.X}");

        // 2. 好感红心行位于标题和按钮下方，首段正文位于红心行下方，绝不压字
        int headerBottom = Math.Max(layout.TitleBlock.Bounds.Bottom, layout.ActionButtonBounds.Value.Bottom);
        Assert.NotNull(layout.HeartRowBounds);
        Assert.True(layout.HeartRowBounds!.Value.Y >= headerBottom + metrics.BlockGap, "好感红心行与标题重叠");
        Assert.True(layout.BodyBlocks.Count == 3);
        Assert.True(
            layout.BodyBlocks[0].Bounds.Y >= layout.HeartRowBounds.Value.Bottom + metrics.BlockGap,
            "首段正文与好感红心行重叠");

        // 3. 所有正文块内部无横向溢出，相邻块严格不重叠
        int maxInnerRight = layout.CardBounds.Right - metrics.CardPaddingX;
        for (int i = 0; i < layout.BodyBlocks.Count; i++)
        {
            var blk = layout.BodyBlocks[i];
            Assert.True(blk.Bounds.Right <= maxInnerRight + 2, $"正文块 {i} 超出卡片右边界");
            if (i > 0)
            {
                Assert.True(
                    blk.Bounds.Y >= layout.BodyBlocks[i - 1].Bounds.Bottom + metrics.BlockGap,
                    $"正文块 {i} 与前一块重叠");
            }
        }

        // 4. 底部提示行绝不戳出卡片底边框
        Assert.NotNull(layout.FooterBlock);
        Assert.True(
            layout.FooterBlock!.Bounds.Y >= layout.BodyBlocks[^1].Bounds.Bottom + metrics.BlockGap,
            "底部提示与最后一段正文重叠");
        Assert.True(
            layout.FooterBlock.Bounds.Bottom <= layout.CardBounds.Bottom - metrics.CardPaddingY,
            $"底部提示 Bottom({layout.FooterBlock.Bounds.Bottom}) 越出卡片底内边距({layout.CardBounds.Bottom - metrics.CardPaddingY})");
    }

    [Fact]
    public void DefaultToggleKeybinds_UsesControllerYNotKeyboardY()
    {
        string binds = ModConfig.DefaultToggleKeybinds;
        Assert.Contains("ControllerY", binds);
        Assert.Contains("RightStick", binds);
        Assert.DoesNotContain("LeftShoulder + Y", binds);
    }

    [Fact]
    public void UiAndCoreSource_DoesNotContainMissingStardewFontGlyphs()
    {
        // 星露谷中文 smallFont 缺失这些字符（如 ♥ 会错绘为 ×、｜ 会消失）
        char[] forbiddenGlyphs = { '♥', '★', '｜', '▶', '⏳', '→' };
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string[] dirsToScan = { Path.Combine(repoRoot, "UI"), Path.Combine(repoRoot, "Core") };

        var violations = new List<string>();
        foreach (string dir in dirsToScan)
        {
            Assert.True(Directory.Exists(dir), $"源码目录不存在: {dir}");
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                string content = File.ReadAllText(file);
                foreach (char bad in forbiddenGlyphs)
                {
                    if (content.Contains(bad))
                        violations.Add($"{Path.GetFileName(file)} 包含星露谷缺字字符 '{bad}'");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join("; ", violations));
    }

    [Fact]
    public void InputNavigationGuard_PreventsSameTickDoubleStepAndAllowsNextStepAfterCooldown()
    {
        var guard = new InputNavigationGuard(navCooldownMs: 135, actionCooldownMs: 160);
        int selected = 0;

        // 模拟同一帧内 receiveGamePadButton(DPadDown) 和 receiveKeyPress(Keys.Down) 连续触发
        if (guard.TryAcquireNavigation(currentTick: 100, nowMs: 1000)) selected++;
        if (guard.TryAcquireNavigation(currentTick: 100, nowMs: 1000)) selected++;
        Assert.Equal(1, selected);

        // 模拟 50ms 后摇杆抖动连发（应被防抖拦截）
        if (guard.TryAcquireNavigation(currentTick: 103, nowMs: 1050)) selected++;
        Assert.Equal(1, selected);

        // 150ms 后正常按第二次下键，精准选中索引 2
        if (guard.TryAcquireNavigation(currentTick: 110, nowMs: 1150)) selected++;
        Assert.Equal(2, selected);
    }

    [Fact]
    public void WrapText_PreventsWidowsLineStartPunctuationAndSplitProgressTags()
    {
        // 1. 绝不让冒号/分号跑到行首
        var lines1 = CardLayoutEngine.WrapText(
            "目前在「潘姆与潘妮家」，今日常去：鹈鹕镇广场 / 木匠罗宾家",
            0.80f,
            340,
            SimulateStardewChineseFont);
        foreach (string l in lines1)
        {
            Assert.False(l.StartsWith('：') || l.StartsWith(':') || l.StartsWith('；') || l.StartsWith(';'),
                $"标点不应出现在行首：{l}");
        }

        // 2. 绝不把 (1/3) 劈成 "(" 和 "1/3)"
        var lines2 = CardLayoutEngine.WrapText(
            "[今日倾向] 大吉日：适合下矿冲层 (1/3)",
            0.84f,
            340,
            SimulateStardewChineseFont);
        Assert.DoesNotContain(lines2, l => l.EndsWith("(") || l.StartsWith("1/3)"));

        // 3. 绝不留 1~2 个孤字在最后一行
        var lines3 = CardLayoutEngine.WrapText(
            "已关注 3 人 · 点此展开全部村民添加关注",
            0.84f,
            340,
            SimulateStardewChineseFont);
        if (lines3.Count >= 2)
            Assert.True(lines3[^1].Trim().Length >= 3, $"最后一行不应只剩孤字：{lines3[^1]}");
    }

    [Theory]
    [InlineData("NativeWood")]
    [InlineData("SteelBlue")]
    [InlineData("SilverLight")]
    [InlineData("WarmWood")]
    [InlineData("Charcoal")]
    public void ThemePresets_ContainCompleteValidHexPalettes(string presetName)
    {
        var palette = PhoneTheme.GetPresetPalette(presetName);
        Assert.NotNull(palette);
        Assert.True(palette!.ContainsKey("shellBody"));
        Assert.True(palette.ContainsKey("textTitle"));
        Assert.True(palette.ContainsKey("textPrimary"));
        Assert.True(palette.ContainsKey("accentPurple"));

        foreach (var kv in palette)
        {
            Assert.StartsWith("#", kv.Value);
            Assert.Equal(7, kv.Value.Length);
        }
    }

    [Fact]
    public void ThemePresets_NativeWoodEnablesNativeWoodStyleFlag()
    {
        Assert.True(PhoneTheme.IsNativeWoodPreset("NativeWood"));
        Assert.True(PhoneTheme.IsNativeWoodPreset(" nativewood "));
        Assert.True(PhoneTheme.IsNativeWoodPreset("WarmWood")); // 旧配置自动平滑迁移到原版手账
        Assert.Equal("SteelBlue", PhoneTheme.NormalizePresetName("Charcoal")); // 旧配置自动迁移
        Assert.False(PhoneTheme.IsNativeWoodPreset("SteelBlue"));
        Assert.False(PhoneTheme.IsNativeWoodPreset("SilverLight"));
    }

    [Fact]
    public void ThemePresets_CustomReturnsNullToPreserveThemeJson()
    {
        Assert.Null(PhoneTheme.GetPresetPalette("Custom"));
    }

    [Fact]
    public void ComputeFittedTextScale_ShrinksOversizedButtonLabelInsideBounds()
    {
        // 未超宽时保持原字号
        Assert.Equal(0.84f, CardLayoutEngine.ComputeFittedTextScale(110f, 160, 0.84f, 12), precision: 3);

        // 手柄长文案超出半宽按钮时自动收缩，收缩后绘制宽度严格 <= containerWidth - padding
        float shrunk = CardLayoutEngine.ComputeFittedTextScale(190f, 152, 0.84f, 12);
        Assert.True(shrunk < 0.84f);
        float fittedWidth = 190f * (shrunk / 0.84f);
        Assert.True(fittedWidth <= 152 - 12 + 0.01f);
    }

    [Fact]
    public void CardLayoutEngine_PortraitAndItemSlotsNeverOverlapTitleOrOverflowCard()
    {
        var metrics = new ThemeMetrics();
        var spec = new CardSpec
        {
            Title = "阿比盖尔",
            PortraitNpcInternalName = "Abigail",
            FriendshipHearts = 4,
            ActionButtonLabel = "已关注",
            ItemIcons = new List<ItemIconSpec>
            {
                new("66", 0, 2),
                new("220", 0, 1),
                new("276", 2, 1),
                new("226", 0, 1),
                new("62", 0, 1),
                new("60", 0, 1)
            },
            BodyBlocks = new List<TextBlockSpec>
            {
                new() { Text = "今日日程：09:00 皮埃尔杂货店(阿比盖尔卧室) -> 13:00 煤矿森林", Scale = metrics.BodyScale }
            }
        };

        var layout = CardLayoutEngine.LayoutCard(spec, 20, 40, 420, metrics, SimulateStardewChineseFont);

        Assert.NotNull(layout.PortraitBounds);
        Assert.NotNull(layout.HeartRowBounds);
        Assert.NotNull(layout.ActionButtonBounds);
        Assert.Equal(6, layout.ItemSlots.Count);

        // 标题与红心必须位于头像右侧，绝不重叠
        Assert.True(layout.TitleBlock.Bounds.X >= layout.PortraitBounds!.Value.Right + 8);
        Assert.True(layout.HeartRowBounds!.Value.X >= layout.PortraitBounds.Value.Right + 8);
        // 物品槽位位于头像与红心下方，且全部在卡片宽度内
        foreach (var slot in layout.ItemSlots)
        {
            Assert.True(slot.Bounds.Y >= layout.PortraitBounds.Value.Bottom);
            Assert.True(slot.Bounds.Right <= layout.CardBounds.Right - metrics.CardPaddingX);
        }
        // 正文位于物品槽位下方且不超出卡片底边
        Assert.True(layout.BodyBlocks[0].Bounds.Y >= layout.ItemSlots[^1].Bounds.Bottom);
        Assert.True(layout.BodyBlocks[0].Bounds.Bottom <= layout.CardBounds.Bottom - metrics.CardPaddingY);
    }

    [Fact]
    public void PhoneLayoutCache_CullsOffscreenCardsAndMapsScrolledCoordinates()
    {
        // 视口纵向区间 [100, 400]，scrollOffset = 250 -> originY = 100 + 10 - 250 = -140
        int viewportTop = 100;
        int viewportBottom = 400;
        int originX = 30;
        int originY = viewportTop + 10 - 250;

        // 卡片 0 在内容区 [0, 120] -> 屏幕 [-140, -20]，完全在视口上方，应剔除
        Assert.False(PhoneLayoutCache.IsRangeVisible(0, 120, originY, viewportTop, viewportBottom));
        // 卡片 1 在内容区 [200, 360] -> 屏幕 [60, 220]，部分进入视口，应绘制
        Assert.True(PhoneLayoutCache.IsRangeVisible(200, 360, originY, viewportTop, viewportBottom));
        // 卡片 2 在内容区 [600, 720] -> 屏幕 [460, 580]，完全在视口下方，应剔除
        Assert.False(PhoneLayoutCache.IsRangeVisible(600, 720, originY, viewportTop, viewportBottom));

        // 屏幕坐标 (120, 160) 应精确映射到内容坐标 (90, 300)
        var (cx, cy) = PhoneLayoutCache.ScreenToContent(120, 160, originX, originY);
        Assert.Equal(90, cx);
        Assert.Equal(300, cy);
        Assert.True(PhoneLayoutCache.ContainsPoint(new LayoutRect(0, 200, 380, 160), cx, cy));
    }

    [Fact]
    public void PhoneLayoutCache_InvalidatesOnlyOnDirtyWidthGamepadOrAdvisorChange()
    {
        var cache = new PhoneLayoutCache();
        Assert.True(cache.NeedsRebuild(contentWidth: 400, gamepadMode: false, advisorSignature: null));

        var card = new CachedCardItem
        {
            Id = "c1",
            Layout = new CardLayoutResult { CardBounds = new LayoutRect(0, 0, 400, 90) },
            IsInteractive = true
        };
        var nonInteractive = new CachedCardItem
        {
            Id = "reply",
            Layout = new CardLayoutResult { CardBounds = new LayoutRect(0, 100, 400, 120) },
            IsInteractive = false
        };

        cache.Commit(400, false, "sig-1", 230, null, null, new[] { card, nonInteractive });
        Assert.False(cache.NeedsRebuild(400, false, "sig-1"));
        Assert.Equal(2, cache.AllCards.Count);
        Assert.Single(cache.InteractiveCards);

        // 宽度、手柄模式、AI 签名或显式 MarkDirty 才触发重建
        Assert.True(cache.NeedsRebuild(420, false, "sig-1"));
        Assert.True(cache.NeedsRebuild(400, true, "sig-1"));
        Assert.True(cache.NeedsRebuild(400, false, "sig-2"));

        cache.MarkDirty();
        Assert.True(cache.NeedsRebuild(400, false, "sig-1"));
    }

    [Fact]
    public void SaveTrackingStore_IsolatesTrackedNpcsAndPinnedQuestPerSaveProfile()
    {
        var profiles = new Dictionary<string, SaveTrackingProfile>(StringComparer.OrdinalIgnoreCase);
        var legacyTracked = new List<string> { "Abigail" };
        string legacyPinned = "legacy-quest";

        string singlePlayerKey = SaveTrackingStore.BuildSaveProfileKey(111111UL, 1001L);
        string multiplayerKey = SaveTrackingStore.BuildSaveProfileKey(222222UL, 2002L);

        // 单人存档：不继承旧版全局关注，独立关注海莉并追踪任务 A
        Assert.Empty(SaveTrackingStore.GetActiveTrackedNpcs(profiles, legacyTracked, singlePlayerKey));
        Assert.Equal("", SaveTrackingStore.GetActivePinnedQuestKey(profiles, legacyPinned, singlePlayerKey));
        Assert.True(SaveTrackingStore.ToggleTrackedNpc(profiles, legacyTracked, singlePlayerKey, "Haley"));
        SaveTrackingStore.SetActivePinnedQuestKey(profiles, v => legacyPinned = v, singlePlayerKey, "quest-a");

        // 切到新开的联机存档：必须完全干净，绝不继承单人存档的关注 NPC 与追踪任务
        var mpTracked = SaveTrackingStore.GetActiveTrackedNpcs(profiles, legacyTracked, multiplayerKey);
        Assert.Empty(mpTracked);
        Assert.Equal("", SaveTrackingStore.GetActivePinnedQuestKey(profiles, legacyPinned, multiplayerKey));

        // 在联机存档关注塞巴斯蒂安后切回单人存档：两者互不干扰
        Assert.True(SaveTrackingStore.ToggleTrackedNpc(profiles, legacyTracked, multiplayerKey, "Sebastian"));
        SaveTrackingStore.SetActivePinnedQuestKey(profiles, v => legacyPinned = v, multiplayerKey, "quest-mp");

        var spTrackedAgain = SaveTrackingStore.GetActiveTrackedNpcs(profiles, legacyTracked, singlePlayerKey);
        Assert.Contains("Haley", spTrackedAgain);
        Assert.DoesNotContain("Sebastian", spTrackedAgain);
        Assert.Equal("quest-a", SaveTrackingStore.GetActivePinnedQuestKey(profiles, legacyPinned, singlePlayerKey));
    }
}
