<div align="center">

# PocketJunimo · 随身祝尼魔

**A lightweight, spoiler-controlled, no-Alt-Tab companion mod for *Stardew Valley* 1.6**

[简体中文](README.md) | **English**

[![Release](https://img.shields.io/github/v/release/YuverlAst/PocketJunimo?label=Latest&color=267A4B)](https://github.com/YuverlAst/PocketJunimo/releases/latest)
[![Stardew Valley](https://img.shields.io/badge/Stardew%20Valley-1.6+-286A9E)](https://www.stardewvalley.net/)
[![SMAPI](https://img.shields.io/badge/SMAPI-4.0+-634B9E)](https://smapi.io/)
[![License](https://img.shields.io/badge/License-MIT-B57214)](LICENSE)

*Stop juggling your controller, phone, and browser wiki tabs. Wake up to a concise morning briefing, pull out a 16-bit pixel handheld anytime to check weather/luck, seasonal milestones, quest inventory, NPC schedules & owned gifts, and optionally consult a multi-model AI advisor.*

**[Download Latest Release](https://github.com/YuverlAst/PocketJunimo/releases/latest)** · **[Installation](#installation)** · **[Controls](#controls)** · **[AI Usage & Token Guide](#optional-ai-advisor--token-usage)**

> **Language Note**: The current `v1.0.0` release features a Simplified Chinese in-game UI and 1.6 guide database. Full English `i18n` localization is planned for a future update.

<br/>

![PocketJunimo In-Game Preview](docs/screenshots/hero-today.png)

</div>

---

## Why PocketJunimo?

Playing *Stardew Valley* on a controller while constantly alt-tabbing to the wiki or scrolling guides on your phone breaks immersion — yet reading full walkthroughs spoils the joy of discovery.

**PocketJunimo** is designed to stay quiet, lightweight, and faithful to the game:
- **100% Free & Offline Core**: Morning briefings, world-wide backpack/chest/fridge inventory scanning, progressive quest hints, and NPC schedule & gift matching all run locally with **zero API key required**.
- **Progressive Spoiler Control (`1/3` → `2/3` → `3/3`)**: Cards start with a gentle direction hint; press once for how/where to obtain, press again for strategic advice.
- **Native Gamepad + Keyboard/Mouse**: Left-docked so it never blocks the vanilla clock or energy bar, with full controller navigation (`R3` / `LB+Y` / D-pad / `LB/RB` / `A` / `X` / `B` / Right Stick scroll).
- **Optional Multi-Model AI Advisor**: Zero background calls — only runs when you explicitly trigger one of 3 focused prompts (*Today's Route*, *Upcoming Milestones*, *Resource & Quest Tradeoffs*), factoring in current time, stamina, walking/horse travel times, shop hours, and NPC schedules.
- **Out-of-the-Box Friendly**: Includes a guided Windows installer/configurator (`一键安装与配置.bat`) and 4 built-in visual themes switchable in-game via GMCM.

---

## Screenshots

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/morning-briefing.png" alt="Morning Briefing" /><br/>
      <b>Morning Lock-Screen Briefing</b><br/>
      <sub>Daily weather, luck, festivals/special events, tracked quest stock & focus NPC</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/quests-progressive.png" alt="Progressive Quest Hints" /><br/>
      <b>Progressive Quest Hints (1/3 → 3/3)</b><br/>
      <sub>Live backpack/chest stock, target NPC schedule & spoiler-tiered clues</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/npc-gifts.png" alt="NPC Schedules and Owned Gifts" /><br/>
      <b>NPC Schedules & World-Wide Gift Matching</b><br/>
      <sub>Vanilla pixel hearts + backpack & exact chest locations for loved/liked gifts</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/ai-advisor.png" alt="Optional AI Advisor" /><br/>
      <b>Optional AI Route Advisor</b><br/>
      <sub>Aware of walking/horse travel times, shop hours & NPC movement windows</sub>
    </td>
  </tr>
</table>

### 4 Built-In Color Themes (Plus Custom `theme.json`)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/hero-today.png" alt="SteelBlue Theme" /><br/>
      <b>Steel Blue (Default)</b>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/theme-silverlight.png" alt="SilverLight Theme" /><br/>
      <b>Silver Light</b>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/theme-charcoal.png" alt="Charcoal Theme" /><br/>
      <b>Retro Charcoal</b>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/theme-warmwood.png" alt="WarmWood Theme" /><br/>
      <b>Stardew Warm Wood</b>
    </td>
  </tr>
</table>

---

## Requirements

1. ***Stardew Valley* 1.6+** (optimized for vanilla 1.6; no separate .NET install needed)
2. **[SMAPI 4.0+](https://smapi.io/)** (required)
3. **[Generic Mod Config Menu (GMCM)](https://www.nexusmods.com/stardewvalley/mods/5098)** (optional, strongly recommended for in-game theme, font size, keybind, and AI configuration)

---

## Installation

### Option A: One-Click Windows Installer (Recommended)

1. Download `PocketJunimo-v1.0.0-Win.zip` from **[Releases](https://github.com/YuverlAst/PocketJunimo/releases/latest)** and **extract all files**.
2. Double-click **`一键安装与配置.bat`** (Windows PowerShell wizard, no extra runtime needed).
3. Enter **`1`** to auto-detect your Steam *Stardew Valley* folder, check SMAPI/GMCM, and install (automatically preserves your existing `config.json` on upgrades).
4. For GOG / Xbox / custom paths, enter **`2`** to pick your folder manually.

### Option B: Manual Installation

1. Extract the release zip and copy the **`PocketJunimo`** folder into `<Stardew Valley>\Mods\`.
2. Verify the path looks like `Mods\PocketJunimo\manifest.json`.

---

## Uninstallation

> PocketJunimo never modifies save files and can be removed cleanly at any time without affecting your saves, SMAPI, or other mods.

### Option A: One-Click Script Uninstall (Recommended)

1. Close *Stardew Valley* and double-click **`一键安装与配置.bat`**.
2. Enter **`6`** and confirm with **`Y`**.
3. Optionally back up your `config.json` (API key & tracked NPCs) to your Desktop (`PocketJunimo-config-backup.json`) before removing `Mods\PocketJunimo`.

### Option B: Manual Uninstall

1. Close the game and open `<Stardew Valley>\Mods\`.
2. Delete the **`PocketJunimo`** folder.

---

## Controls

| Action | Keyboard / Mouse | Gamepad |
| :--- | :--- | :--- |
| Toggle PocketJunimo | `F2` or click bottom-left pixel phone badge | Press Right Stick (`R3`) or `LB + Y` |
| Switch Tabs (Today / Quests / NPCs / Advisor) | Click tab bar, or `Q` / `E` / `←` / `→` | `LB` / `RB` |
| Navigate Cards | Hover / Scroll wheel, or `↑` / `↓` / `W` / `S` | D-Pad / Left Stick Up & Down |
| Expand Details / Trigger Action | Left-click card, or `Enter` / `Space` | `A` |
| Pin Quest / Follow NPC | Click top-right card button | `X` |
| Scroll Long Expanded Cards | Mouse wheel | Right Stick Up & Down |
| Cycle Tracked NPC (Morning Briefing) | Click NPC line, or `Q` / `E` | `LB` / `RB` or `X` |
| Close Menu | `ESC` / Right-click / Click chin Home button | `B` / `Start` / `Back` |
| Hot-Reload Custom Theme | `F5` (after editing `assets/theme.json`) | — |

---

## Optional AI Advisor & Token Usage

> **All local features (Today, Quests, NPCs) work 100% free and offline without any API key.**

### Supported Providers
Native support for **OpenAI-compatible APIs** (DeepSeek, OpenAI, Qwen, Kimi, Zhipu, OpenRouter, **local Ollama**, custom relays), **Google Gemini**, and **Anthropic Claude**. On Windows, system proxy settings are automatically detected for overseas APIs.

### Universal Token Consumption Reference
Because API pricing and free tiers vary widely across providers and change over time, here is the actual token footprint so you can estimate cost against any provider's per-million-token rate:

- **Idle / Local Usage**: **0 tokens** — requests are only sent when you explicitly trigger a prompt on the Advisor tab.
- **Per Request**: **~400–600 input tokens** + **~150–250 output tokens** (under 1,000 tokens total).
- **100 Requests** (roughly an entire heavy in-game year): **~0.05M input + ~0.02M output tokens**.
- **Cost-Saving Tips**:
  - **Zero cost**: Use a provider's free tier or run **Ollama** locally.
  - **Pay-as-you-go**: Prefer fast non-thinking models (*Flash / Mini / Haiku / Chat* tiers) for ~1s responses and minimal cost; you can also adjust `AiMaxTokens` in settings.

> **Privacy**: Your API key is stored strictly locally in `Mods\PocketJunimo\config.json` and is only sent directly to your chosen provider when you click an Advisor button. Never share `config.json` when backing up or sharing your Mods folder.

---

## FAQ

<details>
<summary><b>1. Can I customize the theme and font size without GMCM?</b></summary>
<br/>
Yes! Run <code>一键安装与配置.bat</code> and choose option <code>4</code> to switch themes, dock side, font size tier, and morning popup mode. Advanced users can also edit <code>Mods\PocketJunimo\assets\theme.json</code> directly and press <code>F5</code> in-game to hot-reload.
</details>

<details>
<summary><b>2. Is it compatible with expansion mods like SVE / RSV?</b></summary>
<br/>
Live weather/luck, quest inventory scanning, NPC schedules, and owned gift matching read directly from game memory and work generally. The built-in spoiler-controlled guide database is currently tailored for <b>vanilla 1.6 Year 1 milestones, 22 story/mail/lost-item quests, and 13 key fish</b>.
</details>

<details>
<summary><b>3. What if requests to overseas AI providers time out?</b></summary>
<br/>
PocketJunimo automatically reads your Windows System Proxy settings. Make sure your proxy client has System Proxy enabled, or manually enter your proxy URL (e.g. <code>http://127.0.0.1:10808</code>) in GMCM or the installer wizard.
</details>

---

## License

Created by **Everyu**. Released under the [MIT License](LICENSE). Issues and PRs are welcome!
