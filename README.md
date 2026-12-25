<div align="center">

# 随身祝尼魔 · PocketJunimo

**《星露谷物语》1.6 轻量化、防剧透、不切屏的随身游戏助手**

**简体中文** | [English](#english-documentation)

[![Release](https://img.shields.io/github/v/release/YuverlAst/PocketJunimo?label=最新版本&color=267A4B)](https://github.com/YuverlAst/PocketJunimo/releases/latest)
[![Nexus Mods](https://img.shields.io/badge/Nexus%20Mods-57335-DA8E35)](https://www.nexusmods.com/stardewvalley/mods/57335)
[![Stardew Valley](https://img.shields.io/badge/Stardew%20Valley-1.6+-286A9E)](https://www.stardewvalley.net/)
[![SMAPI](https://img.shields.io/badge/SMAPI-4.0+-634B9E)](https://smapi.io/)
[![License](https://img.shields.io/badge/License-MIT-B57214)](LICENSE)

*不用一边搓手柄一边划手机切屏查攻略：起床自动推送今日重点，随时呼出 16-bit 像素小手机，查看天气运势、节日节点、任务库存、NPC 日程与箱子礼物，以及可选的多模型 AI 顺路参谋。*

**[GitHub Releases 下载](https://github.com/YuverlAst/PocketJunimo/releases/latest)** · **[Nexus Mods 下载](https://www.nexusmods.com/stardewvalley/mods/57335)** · **[B站实机演示](https://www.bilibili.com/video/BV1TZULz8EgC)** · **[快速安装指南](#安装方法二选一)** · **[按键操作一览](#按键操作一览)** · **[AI 消耗参考](#ai-参谋消耗与省钱参考通用)**

<br/>

![随身祝尼魔主界面实机预览](docs/screenshots/hero-today.png)

</div>

---

## 为什么做这个 Mod？

玩《星露谷物语》时，一边握着手柄、一边切屏翻 B站/小黑盒/Wiki 查攻略非常破坏沉浸感；但如果直接看保姆级图文剧透，又会失去开荒探索的乐趣。

**随身祝尼魔（PocketJunimo）** 希望成为你兜里安静的小帮手：
- **本地功能 100% 免费离线可用**：晨间推送、全图背包/箱子/冰箱库存扫描、全图鉴 1.6 原生鱼类水域/季节/时段定位、跨季长线里程碑追踪（矿车/温室/巴士等，已解锁自动静默）、NPC 日程门禁与礼物匹配，以及**免费离线版「今日顺路动线」**全部零费用本地运行，**不填任何 API Key 也能完整使用**。
- **渐进防剧透（`1/3` → `2/3` → `3/3`）**：默认只给方向线索，点一下展开获取方法，再点一下看策略建议，绝不一口气剧透到底。
- **重要物品慎送保护 + 卧室门禁识别**：自动保护技能书、稀有贵重物以及库存不足的献祭/博物馆/任务物品（有富余库存自动放行）；`<2` 心进不去卧室或商店未开门时明确标出最早可遇时间，不吃闭门羹。
- **可选全图一键远程提取（默认关闭，GMCM 开启）**：开启后可在人物页一键取出 1 个推荐礼，或在任务页**按单个收集包或一键批量提取仓库已凑齐的社区中心献祭材料与未捐博物馆藏品**（优先低星不浪费铱星、自动跳过已完成包；联机兼容祝尼魔箱全局锁与防局部刷物）。
- **多存档隔离 + 顺滑性能**：关注 NPC 与追踪任务按「存档 + 农夫」独立保存，单人与联机新档绝不串档；主界面采用内容坐标布局缓存与视口剔除，展开全部村民滚动依然顺滑。
- **原生手柄 + 键鼠双模**：默认 `460×640` 清晰大屏（GMCM 宽度可调至 `560`），全程支持手柄 `R3` / `LB+Y` / 十字键 / 右摇杆视口跟随流畅操作。
- **可选多模型 AI 深度参谋**：仅在你主动触发时才发请求（当日结果常驻缓存、切换不重扣 Token）；由确定性规则骨架锁死节日 22:00 截断、雨天免浇水、四季最优钓鱼水域、共享礼物唯一预分配与出门携带闭环。
- **开箱即用**：内置小白一键安装、在线更新与安全卸载向导（含 AI 一键测通），支持游戏内 4 套配色主题、左右停靠、3 档字号实时切换。

---

## 实机界面预览

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/morning-briefing.png" alt="晨间锁屏推送" /><br/>
      <b>晨间锁屏推送</b><br/>
      <sub>起床自动汇总天气运势、特殊节点、追踪任务与关注 NPC 线索</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/quests-progressive.png" alt="任务渐进防剧透" /><br/>
      <b>任务追踪与渐进防剧透（1/3 → 3/3）</b><br/>
      <sub>实时扫描背包/仓库库存、目标 NPC 今日日程与分步线索</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/npc-gifts.png" alt="人物日程与礼物匹配" /><br/>
      <b>意向 NPC 日程与全图礼物匹配</b><br/>
      <sub>原生像素红心 + 背包/仓库箱子可送礼物定位 + 暂无但最爱清单</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/ai-advisor.png" alt="AI 深度参谋" /><br/>
      <b>可选 AI 顺路参谋（结合路程与 NPC 动线）</b><br/>
      <sub>区分今日动线 / 近期防错过 / 资源取舍，几句话直给重点</sub>
    </td>
  </tr>
</table>

### 4 套内置配色主题一键切换（另支持自定义 `theme.json`）

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/hero-today.png" alt="钢蓝金属主题" /><br/>
      <b>钢蓝金属（默认推荐）</b>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/theme-silverlight.png" alt="浅银护眼主题" /><br/>
      <b>浅银护眼</b>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/theme-charcoal.png" alt="复古炭灰主题" /><br/>
      <b>复古炭灰</b>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/theme-warmwood.png" alt="星露暖木主题" /><br/>
      <b>星露暖木</b>
    </td>
  </tr>
</table>

---

## 前置要求

1. **《星露谷物语》1.6+**（当前专为 1.6 原版优化；游戏与 SMAPI 自带运行环境，无需额外装 .NET）
2. **[SMAPI 4.0+](https://smapi.io/)**（必需，星露谷 Mod 加载器）
3. **[Generic Mod Config Menu (GMCM)](https://www.nexusmods.com/stardewvalley/mods/5098)**（可选，强烈推荐——可在游戏内一键切换主题、字号、按键与 AI 设置）

---

## 安装方法（二选一）

### 方法 A：一键快速安装（推荐小白）

1. 前往 **[Releases 页面](https://github.com/YuverlAst/PocketJunimo/releases/latest)** 下载最新版 `PocketJunimo-v1.4.4-Win.zip` 并**完整解压**。
2. 双击解压目录里的 **`一键安装与配置.bat`**。
3. 输入 **`1`** 回车，向导会自动识别 Steam 星露谷目录、检测 SMAPI / GMCM、完成部署，并在升级时**自动保留你原有的 `config.json`**。
4. 如需手动指定 GOG / Xbox / 非默认目录，输入 **`2`** 选择**自定义安装**。

### 方法 B：传统手动安装（老玩家）

1. 解压发布压缩包，将里面的 **`PocketJunimo`** 文件夹复制到 `<星露谷游戏目录>\Mods\`。
2. 确认目录结构为：`Mods\PocketJunimo\manifest.json`（不要多套一层文件夹）。

---

## 快捷更新方法

当启动游戏时 SMAPI 控制台提示 **PocketJunimo 有新版本** 时，可按以下任一方式无痛升级（均会自动保留你的 `config.json` 配置）：

- **方式 A：脚本一键在线更新（推荐）**
  - 先退出游戏，双击 `Mods\PocketJunimo\一键安装与配置.bat`（安装时会自动保留一份在 Mod 目录内，不用到处找原压缩包），输入 **`5`** 回车即可自动从 GitHub 检测、下载并覆盖升级。
- **方式 B：Vortex / MO2 管理器一键更新（Nexus Mods 用户）**
  - 在管理器内点击检查更新并覆盖即可。
- **方式 C：手动覆盖升级**
  - 下载最新版压缩包后解压运行 `一键安装与配置.bat` 选 **`1`**，或手动覆盖 `PocketJunimo.dll`、`manifest.json` 与 `assets/`（保留 `config.json` 即可）。

---

## 卸载方法（二选一）

> 本 Mod 不修改任何游戏存档数据，随时可以零残留安全卸载，绝不影响你的存档、SMAPI 或其他 Mod。

### 方法 A：一键脚本卸载（推荐）

1. 先退出《星露谷物语》，双击 `Mods\PocketJunimo\一键安装与配置.bat`（或原解压目录中的脚本）。
2. 输入 **`6`** 回车，按提示输入 **`Y`** 确认卸载。
3. 卸载前可选择是否将 `config.json`（含你的 API Key 与关注人物）备份到桌面（`PocketJunimo-config-backup.json`），随后脚本会干净移除 `Mods\PocketJunimo`。

### 方法 B：手动卸载

1. 退出游戏，打开 `<星露谷游戏目录>\Mods\`。
2. 直接删除其中的 **`PocketJunimo`** 文件夹即可。

---

## 按键操作一览

| 操作 | 键盘 / 鼠标 | 手柄 |
| :--- | :--- | :--- |
| 呼出 / 收起随身祝尼魔 | `F2` 或点击左下角像素小手机图标 | 按压右摇杆 (`R3`) 或 `LB + Y` |
| 切换页签（今日/任务/人物/参谋） | 点击底部标签，或按 `Q` / `E` / `←` / `→` | `LB` / `RB` |
| 上下选择卡片 | 鼠标悬停 / 滚轮，或 `↑` / `↓` / `W` / `S` | 十字键 / 左摇杆上下 |
| 展开详情 / 触发操作 | 左键点击卡片，或 `Enter` / `Space` | `A` |
| 追踪任务 / 关注 NPC | 点击卡片右上角按钮 | `X` |
| 晨间推送切换关注 NPC | 点击最下方关注人物行，或 `Q` / `E` | `LB` / `RB` |
| 收起界面 | `ESC` / 鼠标右键 / 点击底部 Home 键 | `B` / `Start` |
| 热重载自定义主题 | `F5`（修改 `assets/theme.json` 免重启生效） | — |

---

## AI 参谋配置与费用说明（可选）

> **不配任何 AI 也能 100% 免费使用「今日 / 任务 / 人物」全部本地功能，以及免费离线版「今日顺路动线」。**

### 快速配置
- **方式 1（推荐）**：双击 **`一键安装与配置.bat`** → 输入 **`3`** → 选服务商并粘贴 API Key → 当场点击 **「一键测试连接」** 确认畅通再进游戏。
- **方式 2**：在游戏内打开 GMCM（Mod 设置）→ **PocketJunimo** → 填入服务商与 API Key 保存即可。
- 原生支持：**DeepSeek（推荐·国内直连）**、通义千问、Kimi、智谱、Google Gemini（自动读 Windows 系统代理）、OpenAI、Claude、OpenRouter、本地 Ollama 与自定义中转站。

### AI 参谋消耗与省钱参考（通用）
不同模型厂商与中转站的单价、免费额度及调价节奏各不相同，这里直接给出**通用 Token 消耗量级**，方便你对照自己所选服务商的「每百万 Token 价格」估算成本：

- **平时 0 消耗**：晨间推送、任务库存扫描、NPC 日程与礼物匹配全部本地运行；仅在你主动点击「参谋」按钮时才会发起一次请求。
- **单次点击约消耗**：**400 ~ 600 输入 Token** + **150 ~ 250 输出 Token**（合计不到 1,000 Token）。
- **累计参考量级**：连续点击 **100 次**参谋（大约覆盖一整个游戏年的高频使用），累计仅消耗约 **0.05M（5 万）输入 + 0.02M（2 万）输出 Token**。
- **通用省钱建议**：
  - **追求 0 元**：可使用提供免费额度的官方 API，或本机运行 **Ollama** 离线模型。
  - **按量付费**：优先选择各家 **轻量 / 高速档非思考模型**（如 Flash / Mini / Haiku / Chat 类），响应快且单价通常只有旗舰推理模型的几分之一；也可以在设置里自由调低「单次最大回复 Token」控制预算。

> **隐私安全**：你的 API Key 仅保存在本机 `Mods\PocketJunimo\config.json` 中，仅在你主动触发参谋按钮时直连你选定的服务商。分享存档或打包 Mods 时请勿附带 `config.json`。

---

## 常见问题（FAQ）

<details>
<summary><b>1. 没有安装 GMCM 能改外观配色和字号吗？</b></summary>
<br/>
可以！双击发布包里的 <code>一键安装与配置.bat</code>，输入 <code>4</code> 即可选择配色主题、左右停靠、字号档位和晨间推送策略；进阶玩家也可以直接编辑 <code>Mods\PocketJunimo\assets\theme.json</code> 并在游戏里按 <code>F5</code> 热重载。
</details>

<details>
<summary><b>2. 支持 SVE / RSV 等大型剧情拓展 Mod 吗？</b></summary>
<br/>
支持基础兼容！每日天气运势、全图箱子库存扫描、NPC 日程与礼物匹配、以及 <b>1.6 原生鱼类水域/季节/时段/天气定位</b>均直接读取游戏运行时数据，可自动显示 SVE 等模组的中文地图名、自定义 NPC 与模组鱼，并已为 SVE 核心区域补充路程估算。内置的防剧透剧情攻略库目前以原版 1.6 为主。
</details>

<details>
<summary><b>3. 使用海外模型（Gemini / OpenAI / Claude）超时怎么办？</b></summary>
<br/>
Mod 会自动读取 Windows「系统代理」设置；请确认你的代理工具已开启系统代理，或在 GMCM / 配置向导的「代理地址」栏手动填写（如 <code>http://127.0.0.1:10808</code>）。国内直连推荐直接使用 DeepSeek。
</details>

---

## 许可协议

本项目由 **Everyu** 制作，基于 [MIT License](LICENSE) 开源。欢迎提 Issue 或 PR 一起完善 1.6 攻略库！

---

<a id="english-documentation"></a>

<div align="center">

## PocketJunimo (English Documentation)

**A lightweight, spoiler-controlled, no-Alt-Tab companion mod for *Stardew Valley* 1.6**

[↑ 返回简体中文](#随身祝尼魔--pocketjunimo) · **[GitHub Releases](https://github.com/YuverlAst/PocketJunimo/releases/latest)** · **[Nexus Mods (#57335)](https://www.nexusmods.com/stardewvalley/mods/57335)** · **[Bilibili Showcase](https://www.bilibili.com/video/BV1TZULz8EgC)**

> **Language Note**: The current `v1.4.4` release features a Simplified Chinese in-game UI and 1.6 guide database. Full English `i18n` localization is planned for a future update.

</div>

### Overview & Key Features

*Stop juggling your controller, phone, and browser wiki tabs.* **PocketJunimo** sits cleanly on the side of your screen as a 16-bit pixel handheld without blocking the clock or energy bar:

- **100% Free & Offline Core**: Morning briefings, world-wide backpack/chest/fridge scanning, native 1.6 `Data/Fish` & `Data/Locations` fish location/time/weather resolver (works for vanilla & modded fish), cross-season milestone tracking (Minecarts, Greenhouse, Desert Bus, etc.), NPC schedules with `<2`-heart bedroom lock detection, surplus-aware gift caution, and a **free offline Daily Route Planner** — **zero API key required**.
- **Progressive Spoiler Control (`1/3` → `2/3` → `3/3`)**: Starts with a gentle direction hint; click/press once for how & where to obtain, and once more for strategic advice.
- **Optional Remote Extraction (Off by Default, Enable in GMCM)**: Pull 1 recommended gift directly from chests/fridges on NPC cards, or **extract ready Community Center bundle items (per-bundle or batch) and undonated Museum items** on the Quests tab (prefers lowest qualifying quality, skips completed bundles, multiplayer host/farmhand & Junimo Chest global mutex safe).
- **Per-Save Isolation & Smooth Performance**: Tracked NPCs and pinned quests are isolated per save & farmer (no cross-save leakage between single-player and multiplayer farms), backed by layout caching and viewport culling for smooth scrolling.
- **Native Gamepad + Keyboard/Mouse**: Full controller support (`R3` / `LB+Y` / D-pad / `LB/RB` / `A` / `X` / `B` / Right Stick viewport-synced scrolling) with comfortable `460×640` default layout (adjustable up to `560px` wide in GMCM).
- **Optional Multi-Model AI Advisor**: Zero background calls & cached per in-game day. Backed by a deterministic strategy skeleton (Festival 22:00 cutoff, rain no-watering, seasonal best fishing spots, unique stock allocation, and verified carry list).
- **4 Built-In Color Themes + Out-of-the-Box Installer**: Switch between *Steel Blue*, *Silver Light*, *Retro Charcoal*, *Stardew Warm Wood*, or custom `theme.json` in GMCM; includes a guided Windows installer/updater/uninstaller (`一键安装与配置.bat`). *(See screenshots gallery above.)*

### Requirements

1. ***Stardew Valley* 1.6+** (optimized for vanilla 1.6; no separate .NET install needed)
2. **[SMAPI 4.0+](https://smapi.io/)** (required)
3. **[Generic Mod Config Menu (GMCM)](https://www.nexusmods.com/stardewvalley/mods/5098)** (optional, strongly recommended for in-game theme, font size, keybind, and AI settings)

### Installation

- **Option A — One-Click Windows Installer (Recommended)**: Download `PocketJunimo-v1.4.4-Win.zip` from [Releases](https://github.com/YuverlAst/PocketJunimo/releases/latest), extract all files, double-click **`一键安装与配置.bat`**, and enter **`1`** (auto-detects Steam path, checks SMAPI/GMCM, preserves existing `config.json` on upgrades). Use **`2`** for GOG / Xbox / custom folders.
- **Option B — Manual Install**: Extract the zip and copy the **`PocketJunimo`** folder into `<Stardew Valley>\Mods\` so `Mods\PocketJunimo\manifest.json` exists.

### Quick Update

When SMAPI notifies you that a new version of **PocketJunimo** is available, update painlessly without losing `config.json`:

- **Option A — One-Click Online Update (Recommended)**: Close the game, double-click `Mods\PocketJunimo\一键安装与配置.bat` (kept inside your mod folder automatically), and enter **`5`** to auto-fetch and install the latest GitHub release while preserving `config.json`.
- **Option B — Mod Manager (Nexus Mods)**: Click **Update** directly in Vortex / MO2.
- **Option C — Manual Upgrade**: Download the new zip and run option **`1`** in the installer, or overwrite `PocketJunimo.dll`, `manifest.json`, and `assets/` while keeping `config.json`.

### Uninstallation

> PocketJunimo never modifies save files and can be removed cleanly at any time without affecting your saves, SMAPI, or other mods.

- **Option A — One-Click Script Uninstall**: Close the game, double-click **`一键安装与配置.bat`**, enter **`6`**, and confirm with **`Y`** (optionally backs up `config.json` to your Desktop).
- **Option B — Manual Uninstall**: Close the game and delete `<Stardew Valley>\Mods\PocketJunimo`.

### Controls

| Action | Keyboard / Mouse | Gamepad |
| :--- | :--- | :--- |
| Toggle PocketJunimo | `F2` or click bottom-left phone badge | Press Right Stick (`R3`) or `LB + Y` |
| Switch Tabs (Today / Quests / NPCs / Advisor) | Click tab bar, or `Q` / `E` / `←` / `→` | `LB` / `RB` |
| Navigate Cards | Hover / Scroll wheel, or `↑` / `↓` / `W` / `S` | D-Pad / Left Stick Up & Down |
| Expand Details / Trigger Action | Left-click card, or `Enter` / `Space` | `A` |
| Pin Quest / Follow NPC | Click top-right card button | `X` |
| Scroll Long Expanded Cards | Mouse wheel | Right Stick Up & Down |
| Cycle Tracked NPC (Morning Briefing) | Click NPC line, or `Q` / `E` | `LB` / `RB` or `X` |
| Close Menu | `ESC` / Right-click / Click chin Home button | `B` / `Start` / `Back` |
| Hot-Reload Custom Theme | `F5` (after editing `assets/theme.json`) | — |

### Optional AI Advisor & Token Usage

- **Supported Providers**: OpenAI-compatible APIs (DeepSeek, OpenAI, Qwen, Kimi, Zhipu, OpenRouter, **local Ollama**, custom relays), **Google Gemini**, and **Anthropic Claude**. Automatically reads Windows System Proxy settings for overseas APIs.
- **Universal Token Footprint**:
  - **Idle / Local Features**: **0 tokens** (100% free and offline).
  - **Per Request**: **~400–600 input tokens** + **~150–250 output tokens** (<1,000 tokens total).
  - **100 Requests** (~1 full in-game year): **~0.05M input + ~0.02M output tokens**.
  - **Tips**: Use a provider's free tier or **Ollama** for zero cost; on pay-as-you-go plans, prefer fast non-thinking models (*Flash / Mini / Haiku / Chat* tiers) and tune `AiMaxTokens` as needed.
- **Privacy**: Your API key is stored strictly locally in `Mods\PocketJunimo\config.json` and only sent directly to your chosen provider when you click an Advisor button.

### FAQ (English)

<details>
<summary><b>1. Can I customize themes & font size without GMCM?</b></summary>
<br/>
Yes — run <code>一键安装与配置.bat</code> and select <code>4</code>, or edit <code>Mods\PocketJunimo\assets\theme.json</code> directly and press <code>F5</code> in-game to hot-reload.
</details>

<details>
<summary><b>2. Is it compatible with SVE / RSV?</b></summary>
<br/>
Yes, basic compatibility is built in! Live weather/luck, inventory scanning, NPC schedules, owned gift matching, and the <b>native 1.6 fish location/season/time/weather resolver</b> all read directly from runtime game data — automatically displaying translated SVE/modded location names, custom NPCs, and modded fish, with travel-time hub mapping for core SVE areas.
</details>

<details>
<summary><b>3. What if overseas AI providers time out?</b></summary>
<br/>
PocketJunimo automatically reads your Windows System Proxy. Ensure System Proxy is enabled in your proxy client, or set the proxy URL manually (e.g. <code>http://127.0.0.1:10808</code>) in GMCM or the setup wizard.
</details>

### License

Created by **Everyu**. Released under the [MIT License](LICENSE). Issues and PRs are welcome!
