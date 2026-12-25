#!/usr/bin/env python3
"""PocketJunimo 结构健康检查与防膨胀棘轮脚本（只读，零第三方依赖）。

用法：
    python scripts/health_check.py
"""

from __future__ import annotations

import io
import re
import sys
from pathlib import Path

# Windows 控制台统一按 UTF-8 输出，避免中文乱码
if sys.stdout.encoding and sys.stdout.encoding.lower() != "utf-8":
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")

REPO_ROOT = Path(__file__).resolve().parent.parent

# 1. 生产代码文件行数棘轮（普通文件默认上限 500 行；历史大文件只降不升）
DEFAULT_MAX_LINES = 500
FILE_LINE_RATCHETS: dict[str, int] = {
    "UI/PocketPhoneMenu.cs": 1675,
    "Core/DailyStrategyPlanner.cs": 665,
    "UI/TextWrapHelper.cs": 620,
}

# 2. 跨层反向依赖棘轮（Core 禁引用 UI，且除历史遗留外禁新增引用 AI）
ALLOWED_CORE_TO_AI_FILES: set[str] = {
    "Core/DailyStrategyPlanner.cs",
}

# 3. 星露谷中文字体缺字元黑名单
FORBIDDEN_GLYPHS = ("♥", "★", "｜", "▶", "⏳", "→")

# 4. 裸 catch（无异常类型）总数棘轮（只降不升）
MAX_BARE_CATCH_COUNT = 21
BARE_CATCH_RE = re.compile(r"^\s*catch\s*$", re.MULTILINE)

# 5. 手柄路由唯一性：UI 层禁止重新引入重复的手柄兜底入口
FORBIDDEN_UI_GAMEPAD_PATTERNS = (
    "receiveGamePadButton",
    "IsGamepadButtonPressed",
)

EXCLUDED_DIRS = {"bin", "obj", ".git", ".vs", "tests"}


def iter_production_cs_files() -> list[tuple[str, Path]]:
    files: list[tuple[str, Path]] = []
    for path in sorted(REPO_ROOT.rglob("*.cs")):
        rel_parts = path.relative_to(REPO_ROOT).parts
        if any(part in EXCLUDED_DIRS for part in rel_parts):
            continue
        rel = "/".join(rel_parts)
        files.append((rel, path))
    return files


def check_file_sizes(files: list[tuple[str, Path]]) -> tuple[list[str], list[str]]:
    errors: list[str] = []
    notes: list[str] = []
    for rel, path in files:
        lines = path.read_text(encoding="utf-8-sig").splitlines()
        count = len(lines)
        limit = FILE_LINE_RATCHETS.get(rel, DEFAULT_MAX_LINES)
        if count > limit:
            errors.append(f"[行数超限] {rel}: {count} 行 > 上限 {limit} 行")
        elif rel in FILE_LINE_RATCHETS and count <= limit - 40:
            notes.append(f"[可收紧棘轮] {rel}: 当前 {count} 行（上限 {limit}），建议下调棘轮")
    return errors, notes


def check_layer_boundaries(files: list[tuple[str, Path]]) -> list[str]:
    errors: list[str] = []
    for rel, path in files:
        text = path.read_text(encoding="utf-8-sig")
        if rel.startswith("Core/"):
            if "using PocketJunimo.UI;" in text:
                errors.append(f"[越层依赖] {rel} 禁止引用 PocketJunimo.UI")
            if "using PocketJunimo.AI;" in text and rel not in ALLOWED_CORE_TO_AI_FILES:
                errors.append(f"[越层依赖] {rel} 禁止新增引用 PocketJunimo.AI")
        elif rel.startswith("Knowledge/"):
            if "using PocketJunimo.UI;" in text or "using PocketJunimo.AI;" in text:
                errors.append(f"[越层依赖] {rel} 禁止引用 UI/AI 层")
    return errors


def check_gamepad_single_route(files: list[tuple[str, Path]]) -> list[str]:
    errors: list[str] = []
    for rel, path in files:
        if not rel.startswith("UI/"):
            continue
        code_lines = [
            line for line in path.read_text(encoding="utf-8-sig").splitlines()
            if not line.lstrip().startswith("//")
        ]
        code_text = "\n".join(code_lines)
        for pattern in FORBIDDEN_UI_GAMEPAD_PATTERNS:
            if pattern in code_text:
                errors.append(
                    f"[手柄路由重复] {rel} 不应包含 {pattern}（请统一经 ModEntry.OnButtonPressed 拦截转发）"
                )

    mod_config = REPO_ROOT / "Config" / "ModConfig.cs"
    if mod_config.exists():
        cfg_text = mod_config.read_text(encoding="utf-8-sig")
        if "LeftShoulder + Y" in cfg_text and "ControllerY" not in cfg_text:
            errors.append("[手柄键防呆] Config/ModConfig.cs 疑似把 ControllerY 误写成了键盘 Y")
    return errors


def check_forbidden_glyphs(files: list[tuple[str, Path]]) -> list[str]:
    errors: list[str] = []
    for rel, path in files:
        if not (rel.startswith("UI/") or rel.startswith("Core/") or rel.startswith("AI/")):
            continue
        text = path.read_text(encoding="utf-8-sig")
        for ch in FORBIDDEN_GLYPHS:
            if ch in text:
                errors.append(f"[缺字字符] {rel} 包含星露谷中文字体缺字元 '{ch}'")
    return errors


def check_bare_catches(files: list[tuple[str, Path]]) -> tuple[list[str], int]:
    total = 0
    for _, path in files:
        text = path.read_text(encoding="utf-8-sig")
        total += len(BARE_CATCH_RE.findall(text))
    errors: list[str] = []
    if total > MAX_BARE_CATCH_COUNT:
        errors.append(
            f"[空 catch 膨胀] 生产代码裸 catch 总数 {total} > 上限 {MAX_BARE_CATCH_COUNT}（请捕获具体异常或记录日志）"
        )
    return errors, total


def main() -> int:
    files = iter_production_cs_files()
    all_errors: list[str] = []

    size_errors, notes = check_file_sizes(files)
    all_errors.extend(size_errors)
    all_errors.extend(check_layer_boundaries(files))
    all_errors.extend(check_gamepad_single_route(files))
    all_errors.extend(check_forbidden_glyphs(files))
    catch_errors, bare_catch_total = check_bare_catches(files)
    all_errors.extend(catch_errors)

    print(f"PocketJunimo Health Check | 扫描生产 .cs 文件：{len(files)} 个 | 裸 catch：{bare_catch_total}/{MAX_BARE_CATCH_COUNT}")
    for note in notes:
        print(f"  TIP: {note}")

    if all_errors:
        print(f"\nFAIL ({len(all_errors)} 项违规)：")
        for err in all_errors:
            print(f"  - {err}")
        return 1

    print("PASS: 所有结构守门项全部通过。")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
