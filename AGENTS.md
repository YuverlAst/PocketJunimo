# PocketJunimo（《随身祝尼魔》）项目指南

> 《星露谷物语》1.6 专属轻量化防剧透辅助 SMAPI Mod（C# / .NET 6）。完整背景与取舍见 `docs/decisions-pocket-junimo.md`。

## 设计红线（改代码前必看）
1. **克制轻量**：本 Mod 只是提升体验的辅助工具；「手机」仅作极简视觉容器以融入世界观，**绝不占据游戏核心设计，不搞多层套娃菜单，越轻越简单越好**。
2. **双模优先**：所有 UI 必须同时支持 **手柄（焦点网格/方向键/LB-RB/A-B）** 与 **键鼠（点击/悬停/滚轮/ESC）**。
3. **防剧透分层**：默认仅展露第 1 级克制线索与库存状态，精确情报（2 级）与策略（3 级）须按需展开。
4. **攻略先核验后入库**：`assets/` 中的攻略库草稿必须经用户审阅确认后再正式合入，不擅自塞入未经核实的社区内容。
5. **配置遇阻不死磕**：遇到环境、SDK、依赖或游戏路径等配置问题卡住时，**立刻停下并清楚告知用户，不要反复盲试死磕**。
6. **密钥安全**：严禁提交包含真实 API Key 的 `config.json`（已在 `.gitignore` 忽略）。

## 目录结构（规划）
- `ModEntry.cs`：SMAPI 入口、事件注册、GMCM 对接与快捷键分发
- `Config/`：`ModConfig.cs` 与 GMCM 软依赖接口
- `Core/`：游戏内存状态采集（天气/运势/库存/箱子/NPC 日程/任务/献祭）与确定性规则引擎
- `Knowledge/`：本地 JSON 攻略库加载与查询
- `AI/`：轻量多模型异步 `HttpClient`（OpenAI 兼容 / Gemini / Claude）
- `UI/`：基于 `IClickableMenu` 的极简手机视觉容器、晨间推送浮层与 4 标签视图
- `assets/`：1.6 中文结构化攻略库 JSON 与精简像素贴图
- `docs/`：需求与架构决策文档、攻略核验草稿

## 常用命令（Windows PowerShell）
- 运行单元测试（攻略库、规则引擎、多模型协议、中文排版越界拦截、手柄键防呆）：
  `dotnet test tests\PocketJunimo.Tests\PocketJunimo.Tests.csproj`
- 本地仅编译验证（默认不污染游戏 `Mods/` 目录）：
  `dotnet build`
- 编译并自动部署到本机星露谷 `Mods/PocketJunimo`（进游戏测试时用）：
  `dotnet build -p:EnableModDeploy=true`
- 游戏内免重启热重载主题与攻略库：打开随身祝尼魔按 `F5`，或在 SMAPI 控制台输入 `pj_reload`（调试晨间卡片输入 `pj_morning`）
- 打包发布 `.zip`：
  `dotnet build -c Release`

## 质量护栏（已自动化拦截）
| 规则 | 由什么拦住 |
|---|---|
| 中文 UI 零越界、零重叠、字号清晰且紧凑 | `CardLayoutEngine` + `LayoutAndConfigTests` |
| 严禁星露谷中文字体缺字元（`♥`/`★`/`｜`/`▶`/`⏳`/`→`） | `UiAndCoreSource_DoesNotContainMissingStardewFontGlyphs` |
| 手柄快捷键必须用 `ControllerY`/`RightStick`，禁写键盘 `Y` | `DefaultToggleKeybinds_UsesControllerYNotKeyboardY` |
| 手柄导航同帧去重防跳格 + 静止鼠标不抢手柄焦点 | `InputNavigationGuard` + `InputNavigationGuard_PreventsSameTickDoubleStepAndAllowsNextStepAfterCooldown` |
| 审美红线（原版木框、紧凑尺寸、去冗杂提示） | `DESIGN.md` + 可热重载 `assets/theme.json` |

## 环境信息
- 目标游戏：Steam 版 Stardew Valley `1.6.15`（默认路径 `D:\Steam\steamapps\common\Stardew Valley`，可通过 `GamePath` 属性覆盖）
- SMAPI 版本：`4.5.2`（目标框架 `net6.0`）
- 软依赖：`spacechase0.GenericModConfigMenu`（未安装时优雅降级）
- 发布渠道与版本管理：GitHub (`YuverlAst/PocketJunimo`) + Nexus Mods (`#57335`)；版本升级（补丁 `x.y.z+1` / 新功能 `x.y+1.0`）由 Agent 统筹规划，**发 GitHub 新版本号前须先征得用户确认**，并在需要同步更新 Nexus Mods、B站视频或小黑盒推文时主动提醒用户。
