<#
.SYNOPSIS
    随身祝尼魔 (PocketJunimo) 一键安装、升级与小白配置向导
.DESCRIPTION
    支持自动定位 Steam/GOG/Xbox 星露谷目录、SMAPI/GMCM 环境检测、升级保留 config.json、
    AI 参谋向导式配置 + 一键测试连通性，以及免 GMCM 的外观预设快速切换。
#>
param(
    [switch]$SelfCheck,
    [switch]$CheckUpdate,
    [string]$GameDirOverride = ""
)

$ErrorActionPreference = "Stop"
try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    [Console]::InputEncoding  = [System.Text.Encoding]::UTF8
    $Host.UI.RawUI.WindowTitle = "随身祝尼魔 (PocketJunimo) 一键安装与配置向导"
} catch {}

# -----------------------------------------------------------------------------
# 路径定位与常量
# -----------------------------------------------------------------------------
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$CandidateSources = @(
    (Join-Path $ScriptDir "PocketJunimo"),
    (Join-Path (Split-Path -Parent $ScriptDir) "PocketJunimo"),
    (Join-Path (Split-Path -Parent $ScriptDir) "bin\Release\net6.0"),
    (Join-Path (Split-Path -Parent $ScriptDir) "bin\Debug\net6.0")
)

$ProviderCatalog = @(
    @{ Key = "DeepSeek";     Label = "DeepSeek（推荐 · 国内直连，性价比极高）"; DefaultModel = "deepseek-chat";           BaseUrl = "https://api.deepseek.com/v1";                              Protocol = "OpenAI"; NeedsKey = $true;  NeedsProxyHint = $false }
    @{ Key = "Qwen";         Label = "通义千问 Qwen（国内直连）";               DefaultModel = "qwen-flash";              BaseUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1";        Protocol = "OpenAI"; NeedsKey = $true;  NeedsProxyHint = $false }
    @{ Key = "Kimi";         Label = "Kimi 月之暗面（国内直连）";               DefaultModel = "kimi-k3.1-pro-highspeed"; BaseUrl = "https://api.moonshot.cn/v1";                               Protocol = "OpenAI"; NeedsKey = $true;  NeedsProxyHint = $false }
    @{ Key = "Zhipu";        Label = "智谱清言 GLM（国内直连）";                DefaultModel = "glm-5.3-flash";           BaseUrl = "https://open.bigmodel.cn/api/paas/v4";                     Protocol = "OpenAI"; NeedsKey = $true;  NeedsProxyHint = $false }
    @{ Key = "Gemini";       Label = "Google Gemini（海外 · 需系统代理）";      DefaultModel = "gemini-3.5-flash-lite";   BaseUrl = "https://generativelanguage.googleapis.com/v1beta";         Protocol = "Gemini"; NeedsKey = $true;  NeedsProxyHint = $true  }
    @{ Key = "OpenAI";       Label = "OpenAI GPT（海外 · 需系统代理）";         DefaultModel = "gpt-6-luna";              BaseUrl = "https://api.openai.com/v1";                                Protocol = "OpenAI"; NeedsKey = $true;  NeedsProxyHint = $true  }
    @{ Key = "Claude";       Label = "Anthropic Claude（海外 · 需系统代理）";   DefaultModel = "claude-haiku-5-5";        BaseUrl = "https://api.anthropic.com/v1";                             Protocol = "Claude"; NeedsKey = $true;  NeedsProxyHint = $true  }
    @{ Key = "Ollama";       Label = "Ollama（本机免费离线模型）";              DefaultModel = "qwen2.5:7b";              BaseUrl = "http://localhost:11434/v1";                                Protocol = "OpenAI"; NeedsKey = $false; NeedsProxyHint = $false }
    @{ Key = "CustomOpenAI"; Label = "自定义兼容接口 / 中转站";                 DefaultModel = "deepseek-flash";          BaseUrl = "";                                                         Protocol = "OpenAI"; NeedsKey = $true;  NeedsProxyHint = $false }
)

function Write-Banner {
    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host "       随身祝尼魔 (PocketJunimo) 安装与配置向导" -ForegroundColor White
    Write-Host "   《星露谷物语》1.6 轻量化防剧透随身助手 · 开箱即用版" -ForegroundColor DarkGray
    Write-Host "============================================================" -ForegroundColor Cyan
}

function Write-Ok([string]$msg)   { Write-Host "  [OK] $msg" -ForegroundColor Green }
function Write-Warn([string]$msg) { Write-Host "  [提示] $msg" -ForegroundColor Yellow }
function Write-Err([string]$msg)  { Write-Host "  [错误] $msg" -ForegroundColor Red }
function Write-Info([string]$msg) { Write-Host "  [信息] $msg" -ForegroundColor Gray }

function Find-ModSourceDir {
    foreach ($dir in $CandidateSources) {
        if ((Test-Path (Join-Path $dir "PocketJunimo.dll")) -and (Test-Path (Join-Path $dir "manifest.json"))) {
            return $dir
        }
    }
    return $null
}

function Get-WindowsSystemProxy {
    try {
        $reg = Get-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings" -ErrorAction SilentlyContinue
        if ($null -ne $reg -and $reg.ProxyEnable -eq 1 -and -not [string]::IsNullOrWhiteSpace($reg.ProxyServer)) {
            $raw = [string]$reg.ProxyServer
            if ($raw -match "https=([^;]+)") { $raw = $Matches[1] }
            elseif ($raw -match "http=([^;]+)") { $raw = $Matches[1] }
            elseif ($raw.Contains(";")) { $raw = $raw.Split(";")[0] }
            $raw = $raw.Trim()
            if ($raw -and $raw -notmatch "://") { $raw = "http://$raw" }
            return $raw
        }
    } catch {}
    return ""
}

function Find-StardewGameDir {
    if (-not [string]::IsNullOrWhiteSpace($GameDirOverride) -and (Test-Path $GameDirOverride)) {
        return $GameDirOverride
    }

    $candidates = New-Object System.Collections.Generic.List[string]

    # 1. 从 Steam 注册表 + libraryfolders.vdf 自动发现所有盘符 Steam 库
    $steamPaths = @()
    foreach ($regPath in @("HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam", "HKLM:\SOFTWARE\Valve\Steam")) {
        try {
            $p = Get-ItemProperty -Path $regPath -ErrorAction SilentlyContinue
            if ($p.SteamPath)   { $steamPaths += ($p.SteamPath -replace "/", "\") }
            if ($p.InstallPath) { $steamPaths += ($p.InstallPath -replace "/", "\") }
        } catch {}
    }

    foreach ($sp in ($steamPaths | Select-Object -Unique)) {
        if (-not (Test-Path $sp)) { continue }
        $candidates.Add((Join-Path $sp "steamapps\common\Stardew Valley"))
        $vdf = Join-Path $sp "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            $content = Get-Content -Path $vdf -Raw -ErrorAction SilentlyContinue
            $matches = [regex]::Matches($content, '"path"\s+"([^"]+)"')
            foreach ($m in $matches) {
                $libPath = $m.Groups[1].Value -replace "\\\\", "\"
                $candidates.Add((Join-Path $libPath "steamapps\common\Stardew Valley"))
            }
        }
    }

    # 2. 常见默认路径兜底（Steam / GOG / Xbox）
    foreach ($drive in @("C", "D", "E", "F", "G")) {
        $candidates.Add("${drive}:\Steam\steamapps\common\Stardew Valley")
        $candidates.Add("${drive}:\SteamLibrary\steamapps\common\Stardew Valley")
        $candidates.Add("${drive}:\Program Files (x86)\Steam\steamapps\common\Stardew Valley")
        $candidates.Add("${drive}:\GOG Games\Stardew Valley")
        $candidates.Add("${drive}:\XboxGames\Stardew Valley\Content")
    }

    foreach ($c in ($candidates | Select-Object -Unique)) {
        if ((Test-Path (Join-Path $c "Stardew Valley.exe")) -or (Test-Path (Join-Path $c "StardewModdingAPI.exe"))) {
            return $c
        }
    }
    return ""
}

function Select-CustomGameDir {
    Write-Host ""
    Write-Info "你可以直接粘贴《星露谷物语》安装目录，或直接回车弹出文件夹选择窗口。"
    $typed = Read-Host "  请输入目录路径（直接回车打开浏览窗口）"
    if (-not [string]::IsNullOrWhiteSpace($typed)) {
        $clean = $typed.Trim().Trim('"')
        if ((Split-Path -Leaf $clean) -ieq "Mods") {
            $clean = Split-Path -Parent $clean
        }
        return $clean
    }

    try {
        Add-Type -AssemblyName System.Windows.Forms
        $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
        $dlg.Description = "请选择《星露谷物语》游戏根目录（包含 StardewModdingAPI.exe 的文件夹）"
        $dlg.ShowNewFolderButton = $false
        if ($dlg.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK) {
            $selected = $dlg.SelectedPath
            if ((Split-Path -Leaf $selected) -ieq "Mods") {
                $selected = Split-Path -Parent $selected
            }
            return $selected
        }
    } catch {
        Write-Warn "无法打开图形目录选择框，请直接输入路径。"
    }
    return ""
}

function Mask-Secret([string]$secret) {
    if ([string]::IsNullOrWhiteSpace($secret)) { return "（未填写）" }
    if ($secret.Length -le 8) { return "****" }
    return $secret.Substring(0, 4) + "****" + $secret.Substring($secret.Length - 4)
}

function Get-OrCreateConfig([string]$configPath) {
    $defaults = [ordered]@{
        TogglePhoneKeys   = "F2, RightStick, LeftShoulder + ControllerY"
        ShowCornerBadge   = $true
        MorningPopupMode  = "Always"
        TrackedNpcs       = @()
        PinnedQuestKey    = ""
        UiThemePreset     = "SteelBlue"
        UiPanelDock       = "left"
        UiFontSizePreset  = "Standard"
        UiPanelWidth      = 400
        AiEnabled         = $true
        AiProvider        = "DeepSeek"
        AiApiKey          = ""
        AiBaseUrl         = ""
        AiProxyUrl        = ""
        AiModel           = ""
        AiMaxTokens       = 450
        AiTimeoutSeconds  = 25
    }

    if (Test-Path $configPath) {
        try {
            $existing = Get-Content -Path $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
            foreach ($prop in $existing.PSObject.Properties) {
                $defaults[$prop.Name] = $prop.Value
            }
        } catch {
            Write-Warn "读取旧 config.json 失败，将使用默认配置重建：$($_.Exception.Message)"
        }
    }
    return $defaults
}

function Save-ConfigJson([string]$configPath, $configObj) {
    $dir = Split-Path -Parent $configPath
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $json = $configObj | ConvertTo-Json -Depth 6
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($configPath, $json, $utf8NoBom)
}

function Test-GameRunning {
    $procs = Get-Process -Name "Stardew Valley", "StardewModdingAPI" -ErrorAction SilentlyContinue
    return ($null -ne $procs -and $procs.Count -gt 0)
}

function Invoke-InstallMod([string]$gameDir, [bool]$keepExistingConfig = $true) {
    $srcDir = Find-ModSourceDir
    if (-not $srcDir) {
        Write-Err "未找到 Mod 编译文件（PocketJunimo.dll / manifest.json），请确认压缩包已完整解压。"
        return $false
    }

    if ([string]::IsNullOrWhiteSpace($gameDir) -or -not (Test-Path $gameDir)) {
        Write-Err "游戏目录不存在：$gameDir"
        return $false
    }

    $hasSmapi = Test-Path (Join-Path $gameDir "StardewModdingAPI.exe")
    if (-not $hasSmapi) {
        Write-Warn "在该目录下未检测到 SMAPI（StardewModdingAPI.exe）！"
        Write-Info "《星露谷物语》所有 C# Mod 都需要先安装 SMAPI（无需单独装 .NET，SMAPI 自带运行环境）。"
        Write-Info "官方下载地址：https://smapi.io"
        $openSmapi = Read-Host "  是否立刻打开浏览器前往 SMAPI 官网下载？(Y/N，默认 N)"
        if ($openSmapi -match "^[yY]") {
            try { Start-Process "https://smapi.io" } catch {}
        }
        $cont = Read-Host "  仍要先把随身祝尼魔复制到 Mods 目录吗（装完 SMAPI 即可直接生效）？(Y/N，默认 Y)"
        if ($cont -match "^[nN]") { return $false }
    } else {
        Write-Ok "已检测到 SMAPI 运行环境。"
    }

    $modsDir = Join-Path $gameDir "Mods"
    $hasGmcm = (Test-Path (Join-Path $modsDir "GenericModConfigMenu"))
    if ($hasGmcm) {
        Write-Ok "已检测到 Generic Mod Config Menu (GMCM)，可在游戏内可视化调设置。"
    } else {
        Write-Warn "未检测到 Generic Mod Config Menu (GMCM)。"
        Write-Info "不装 GMCM 也能正常使用本 Mod（可随时用本脚本 [3]/[4] 改配置），但装上后可在游戏里直接调主题与按键："
        Write-Info "官方下载页：https://www.nexusmods.com/stardewvalley/mods/5098"
        $openGmcm = Read-Host "  是否打开浏览器查看 GMCM 下载页？(Y/N，默认 N)"
        if ($openGmcm -match "^[yY]") {
            try { Start-Process "https://www.nexusmods.com/stardewvalley/mods/5098" } catch {}
        }
    }

    if (Test-GameRunning) {
        Write-Warn "检测到《星露谷物语》正在运行，直接覆盖 DLL 会失败。"
        Write-Info "请先退出游戏，再按回车继续安装（或输入 Q 返回主菜单）。"
        $ans = Read-Host "  确认已退出游戏后按回车继续"
        if ($ans -match "^[qQ]") { return $false }
        if (Test-GameRunning) {
            Write-Err "游戏仍在运行，已取消覆盖以免损坏文件。"
            return $false
        }
    }

    $targetDir = Join-Path $modsDir "PocketJunimo"
    $legacyDir = Join-Path $modsDir "PelicanPocket"
    $backupConfig = $null
    $existingConfigPath = Join-Path $targetDir "config.json"
    $legacyConfigPath   = Join-Path $legacyDir "config.json"
    if ($keepExistingConfig -and (Test-Path $existingConfigPath)) {
        $backupConfig = [System.IO.File]::ReadAllText($existingConfigPath, [System.Text.Encoding]::UTF8)
        Write-Ok "已备份原有 config.json，升级安装不会丢失你的 API Key 和关注人物。"
    } elseif ($keepExistingConfig -and (Test-Path $legacyConfigPath)) {
        $backupConfig = [System.IO.File]::ReadAllText($legacyConfigPath, [System.Text.Encoding]::UTF8)
        Write-Ok "检测到旧版 PelicanPocket 配置，已自动迁移你的 API Key 与关注人物到 PocketJunimo！"
        Write-Warn "提醒：安装完成后请手动删除旧的 Mods\\PelicanPocket 文件夹，避免新旧两版同时加载。"
    }

    if (-not (Test-Path $targetDir)) {
        New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
    }

    # 复制核心文件与 assets 目录（绝不携带源目录可能存在的 config.json）
    Copy-Item -Path (Join-Path $srcDir "PocketJunimo.dll") -Destination $targetDir -Force
    Copy-Item -Path (Join-Path $srcDir "manifest.json") -Destination $targetDir -Force
    if (Test-Path (Join-Path $srcDir "PocketJunimo.pdb")) {
        Copy-Item -Path (Join-Path $srcDir "PocketJunimo.pdb") -Destination $targetDir -Force
    }

    $srcAssets = Join-Path $srcDir "assets"
    $dstAssets = Join-Path $targetDir "assets"
    if (Test-Path $srcAssets) {
        if (-not (Test-Path $dstAssets)) { New-Item -ItemType Directory -Path $dstAssets -Force | Out-Null }
        Copy-Item -Path (Join-Path $srcAssets "*") -Destination $dstAssets -Recurse -Force
    }

    # 顺手把一键安装/更新向导复制到 Mod 目录内，方便以后收到 SMAPI 更新提示时随时双击在线升级
    $batSrc = Join-Path (Split-Path -Parent $ScriptDir) "一键安装与配置.bat"
    if (-not (Test-Path $batSrc)) { $batSrc = Join-Path $ScriptDir "一键安装与配置.bat" }
    if (Test-Path $batSrc) {
        Copy-Item -Path $batSrc -Destination $targetDir -Force
        $dstTools = Join-Path $targetDir "tools"
        if (-not (Test-Path $dstTools)) { New-Item -ItemType Directory -Path $dstTools -Force | Out-Null }
        Copy-Item -Path $MyInvocation.MyCommand.Path -Destination (Join-Path $dstTools "PocketJunimoInstaller.ps1") -Force
    }

    if ($null -ne $backupConfig) {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllText($existingConfigPath, $backupConfig, $utf8NoBom)
    } elseif (-not $keepExistingConfig -and (Test-Path $existingConfigPath)) {
        Remove-Item -Path $existingConfigPath -Force
    }

    Write-Ok "安装完成！目标路径：$targetDir"
    return $true
}

function Test-AiConnection($configObj) {
    $providerKey = [string]$configObj["AiProvider"]
    $apiKey      = ([string]$configObj["AiApiKey"]).Trim()
    $model       = ([string]$configObj["AiModel"]).Trim()
    $baseUrl     = ([string]$configObj["AiBaseUrl"]).Trim()
    $proxyUrl    = ([string]$configObj["AiProxyUrl"]).Trim()

    $preset = $ProviderCatalog | Where-Object { $_.Key -ieq $providerKey } | Select-Object -First 1
    if ($null -eq $preset) {
        Write-Err "未知的服务商：$providerKey"
        return
    }

    if ($preset.NeedsKey -and [string]::IsNullOrWhiteSpace($apiKey)) {
        Write-Err "尚未填写 API Key，无法测试连接。"
        return
    }

    if ([string]::IsNullOrWhiteSpace($model))   { $model = $preset.DefaultModel }
    if ([string]::IsNullOrWhiteSpace($baseUrl)) { $baseUrl = $preset.BaseUrl }
    $baseUrl = $baseUrl.TrimEnd("/")

    if ([string]::IsNullOrWhiteSpace($proxyUrl)) {
        $proxyUrl = Get-WindowsSystemProxy
    }

    Write-Host ""
    Write-Info "正在测试连接：服务商=$providerKey | 模型=$model"
    if (-not [string]::IsNullOrWhiteSpace($proxyUrl)) {
        Write-Info "使用代理：$proxyUrl"
    }

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

        $headers = @{ "Content-Type" = "application/json" }
        $url = ""
        $bodyObj = $null

        if ($preset.Protocol -eq "Gemini") {
            $url = "$baseUrl/models/${model}:generateContent?key=$([uri]::EscapeDataString($apiKey))"
            $bodyObj = @{
                contents = @(@{ parts = @(@{ text = "请只回复四个字：连接成功" }) })
                generationConfig = @{ maxOutputTokens = 32; temperature = 0.1 }
            }
        } elseif ($preset.Protocol -eq "Claude") {
            $url = "$baseUrl/messages"
            $headers["x-api-key"] = $apiKey
            $headers["anthropic-version"] = "2023-06-01"
            $bodyObj = @{
                model = $model
                max_tokens = 32
                messages = @(@{ role = "user"; content = "请只回复四个字：连接成功" })
            }
        } else {
            $url = "$baseUrl/chat/completions"
            if (-not [string]::IsNullOrWhiteSpace($apiKey)) {
                $headers["Authorization"] = "Bearer $apiKey"
            }
            $bodyObj = @{
                model = $model
                max_tokens = 32
                temperature = 0.1
                messages = @(@{ role = "user"; content = "请只回复四个字：连接成功" })
            }
        }

        $jsonBody = $bodyObj | ConvertTo-Json -Depth 8 -Compress
        $bodyBytes = [System.Text.Encoding]::UTF8.GetBytes($jsonBody)

        $params = @{
            Uri             = $url
            Method          = "Post"
            Headers         = $headers
            Body            = $bodyBytes
            TimeoutSec      = 20
            UseBasicParsing = $true
            ErrorAction     = "Stop"
        }
        if (-not [string]::IsNullOrWhiteSpace($proxyUrl) -and $providerKey -ine "Ollama") {
            $params["Proxy"] = $proxyUrl
        }

        # Windows PowerShell 5.1 中 Invoke-RestMethod 在服务端未显式返回 charset=utf-8 时会误按 Latin-1 解码导致中文乱码；
        # 改用 Invoke-WebRequest 读取原始字节流并强制按 UTF-8 解码后再解析 JSON。
        $webResp = Invoke-WebRequest @params
        $sw.Stop()

        $rawStream = $webResp.RawContentStream
        if ($null -ne $rawStream -and $rawStream.CanSeek) {
            $rawStream.Position = 0
            $reader = New-Object System.IO.StreamReader($rawStream, [System.Text.Encoding]::UTF8)
            $rawJson = $reader.ReadToEnd()
            $reader.Dispose()
        } else {
            $rawJson = [System.Text.Encoding]::UTF8.GetString([System.Text.Encoding]::GetEncoding("ISO-8859-1").GetBytes($webResp.Content))
        }
        $resp = $rawJson | ConvertFrom-Json

        $replyText = ""
        if ($preset.Protocol -eq "Gemini") {
            $replyText = $resp.candidates[0].content.parts[0].text
        } elseif ($preset.Protocol -eq "Claude") {
            $replyText = $resp.content[0].text
        } else {
            $replyText = $resp.choices[0].message.content
        }
        if ($replyText) { $replyText = $replyText.Trim() }

        Write-Ok ("连接成功！耗时 {0:F1} 秒，模型回复：{1}" -f $sw.Elapsed.TotalSeconds, $replyText)
    } catch {
        $sw.Stop()
        $msg = $_.Exception.Message
        Write-Err ("连接失败（耗时 {0:F1} 秒）：{1}" -f $sw.Elapsed.TotalSeconds, $msg)
        if ($msg -match "401|403") {
            Write-Warn "排查建议：API Key 填写错误、已过期，或账户余额不足。"
        } elseif ($msg -match "404") {
            Write-Warn "排查建议：模型名称（$model）或自定义地址不正确，建议留空使用推荐默认模型。"
        } elseif ($msg -match "超时|timed out|无法连接|Unable to connect") {
            if ($preset.NeedsProxyHint) {
                Write-Warn "排查建议：该海外服务需要代理。请确认代理软件已开启「系统代理」，或手动填写代理地址（如 http://127.0.0.1:10808）。"
            } else {
                Write-Warn "排查建议：请检查网络连接，或稍后重试。"
            }
        }
    }
}

function Invoke-AiWizard([string]$gameDir) {
    $configPath = Join-Path $gameDir "Mods\PocketJunimo\config.json"
    $cfg = Get-OrCreateConfig $configPath

    Write-Host ""
    Write-Host "---------------- AI 深度参谋配置向导 ----------------" -ForegroundColor Cyan
    Write-Info "说明：不配置 AI 也能 100% 免费使用晨间简报、任务库存与 NPC 礼物匹配。"
    Write-Info "当前服务商：$($cfg['AiProvider']) | 当前密钥：$(Mask-Secret $cfg['AiApiKey'])"
    Write-Host ""
    for ($i = 0; $i -lt $ProviderCatalog.Count; $i++) {
        Write-Host ("  [{0}] {1}" -f ($i + 1), $ProviderCatalog[$i].Label)
    }
    Write-Host "  [0] 关闭 AI 参谋（纯免费离线模式）"
    Write-Host ""

    $choice = Read-Host "  请选择服务商编号（1-9 / 0，直接回车保持当前）"
    if ($choice -eq "0") {
        $cfg["AiEnabled"] = $false
        Save-ConfigJson $configPath $cfg
        Write-Ok "已切换为纯离线免费模式（禁止任何对外联网）。"
        return
    }

    if ($choice -match "^[1-9]$") {
        $idx = [int]$choice - 1
        if ($idx -ge 0 -and $idx -lt $ProviderCatalog.Count) {
            $chosen = $ProviderCatalog[$idx]
            $cfg["AiEnabled"]  = $true
            $cfg["AiProvider"] = $chosen.Key
            $cfg["AiModel"]    = ""
            $cfg["AiBaseUrl"]  = ""
        }
    }

    $activePreset = $ProviderCatalog | Where-Object { $_.Key -ieq $cfg["AiProvider"] } | Select-Object -First 1
    if ($activePreset.NeedsKey) {
        $keyInput = Read-Host "  请粘贴 API Key（直接回车保留当前密钥）"
        if (-not [string]::IsNullOrWhiteSpace($keyInput)) {
            $cfg["AiApiKey"] = $keyInput.Trim()
        }
    }

    if ($cfg["AiProvider"] -eq "CustomOpenAI") {
        $urlInput = Read-Host "  请输入兼容接口 Base URL（例如 https://your-relay.com/v1）"
        if (-not [string]::IsNullOrWhiteSpace($urlInput)) {
            $cfg["AiBaseUrl"] = $urlInput.Trim()
        }
    }

    $modelHint = if ($activePreset) { $activePreset.DefaultModel } else { "" }
    $modelInput = Read-Host "  自定义模型名（直接回车使用推荐默认：$modelHint）"
    if (-not [string]::IsNullOrWhiteSpace($modelInput)) {
        $cfg["AiModel"] = $modelInput.Trim()
    }

    $sysProxy = Get-WindowsSystemProxy
    if ($activePreset -and $activePreset.NeedsProxyHint) {
        $proxyHint = if ($sysProxy) { "已自动检测到系统代理：$sysProxy" } else { "未检测到系统代理" }
        Write-Info $proxyHint
        $proxyInput = Read-Host "  代理地址（直接回车自动读取系统代理，或手动填 http://127.0.0.1:端口）"
        if (-not [string]::IsNullOrWhiteSpace($proxyInput)) {
            $cfg["AiProxyUrl"] = $proxyInput.Trim()
        }
    }

    Save-ConfigJson $configPath $cfg
    Write-Ok "AI 配置已保存到：$configPath"

    $doTest = Read-Host "  是否立刻「一键测试连接」？(Y/N，默认 Y)"
    if ($doTest -notmatch "^[nN]") {
        Test-AiConnection $cfg
    }
}

function Invoke-UiQuickConfig([string]$gameDir) {
    $configPath = Join-Path $gameDir "Mods\PocketJunimo\config.json"
    $cfg = Get-OrCreateConfig $configPath

    Write-Host ""
    Write-Host "---------------- 外观与交互快速自定义 ----------------" -ForegroundColor Cyan
    Write-Info "当前设置：主题=$($cfg['UiThemePreset']) | 停靠=$($cfg['UiPanelDock']) | 字号=$($cfg['UiFontSizePreset']) | 晨间推送=$($cfg['MorningPopupMode'])"
    Write-Host ""
    Write-Host "  配色主题："
    Write-Host "    [1] 钢蓝金属（默认推荐，清爽提亮）"
    Write-Host "    [2] 复古炭灰（经典深灰机身）"
    Write-Host "    [3] 浅银护眼（明亮浅银白机身）"
    Write-Host "    [4] 星露暖木（呼应原版暖木色调）"
    Write-Host "    [5] 自定义（读取 assets/theme.json）"
    $t = Read-Host "  请选择主题编号（直接回车保持不变）"
    switch ($t) {
        "1" { $cfg["UiThemePreset"] = "SteelBlue" }
        "2" { $cfg["UiThemePreset"] = "Charcoal" }
        "3" { $cfg["UiThemePreset"] = "SilverLight" }
        "4" { $cfg["UiThemePreset"] = "WarmWood" }
        "5" { $cfg["UiThemePreset"] = "Custom" }
    }

    Write-Host ""
    Write-Host "  停靠位置：[1] 屏幕左侧（推荐，避开时钟）  [2] 屏幕右侧"
    $d = Read-Host "  请选择（直接回车保持不变）"
    if ($d -eq "1") { $cfg["UiPanelDock"] = "left" }
    elseif ($d -eq "2") { $cfg["UiPanelDock"] = "right" }

    Write-Host ""
    Write-Host "  字号档位：[1] 紧凑  [2] 标准（推荐）  [3] 大号护眼"
    $f = Read-Host "  请选择（直接回车保持不变）"
    switch ($f) {
        "1" { $cfg["UiFontSizePreset"] = "Compact" }
        "2" { $cfg["UiFontSizePreset"] = "Standard" }
        "3" { $cfg["UiFontSizePreset"] = "Large" }
    }

    Write-Host ""
    Write-Host "  每日晨间推送：[1] 每天弹出  [2] 仅节日/绿雨等特殊日  [3] 关闭自动弹出"
    $m = Read-Host "  请选择（直接回车保持不变）"
    switch ($m) {
        "1" { $cfg["MorningPopupMode"] = "Always" }
        "2" { $cfg["MorningPopupMode"] = "SpecialDaysOnly" }
        "3" { $cfg["MorningPopupMode"] = "Disabled" }
    }

    Save-ConfigJson $configPath $cfg
    Write-Ok "外观与交互配置已保存！进游戏立即生效（如已安装 GMCM 也可随时在游戏里切换）。"
}

function Invoke-OnlineUpdate([string]$gameDir, [bool]$checkOnly = $false) {
    Write-Host ""
    Write-Host "---------------- 检查并一键在线更新 (GitHub) ----------------" -ForegroundColor Cyan

    $targetDir = if ($gameDir) { Join-Path $gameDir "Mods\PocketJunimo" } else { "" }
    $localVerStr = "未安装"
    $localVerObj = $null
    if ($targetDir -and (Test-Path (Join-Path $targetDir "manifest.json"))) {
        try {
            $mf = Get-Content (Join-Path $targetDir "manifest.json") -Raw -Encoding UTF8 | ConvertFrom-Json
            $localVerStr = [string]$mf.Version
            [Version]::TryParse($localVerStr, [ref]$localVerObj) | Out-Null
        } catch {}
    }
    Write-Info "本地已安装版本：$localVerStr"

    $proxyUrl = Get-WindowsSystemProxy
    if ($proxyUrl) { Write-Info "使用 Windows 系统代理：$proxyUrl" }
    Write-Info "正在向 GitHub 查询最新版本..."

    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $apiParams = @{
            Uri             = "https://api.github.com/repos/YuverlAst/PocketJunimo/releases/latest"
            Method          = "Get"
            Headers         = @{ "User-Agent" = "PocketJunimo-Updater"; "Accept" = "application/vnd.github+json" }
            TimeoutSec      = 20
            UseBasicParsing = $true
            ErrorAction     = "Stop"
        }
        if ($proxyUrl) { $apiParams["Proxy"] = $proxyUrl }

        $webResp = Invoke-WebRequest @apiParams
        $rawStream = $webResp.RawContentStream
        if ($null -ne $rawStream -and $rawStream.CanSeek) {
            $rawStream.Position = 0
            $reader = New-Object System.IO.StreamReader($rawStream, [System.Text.Encoding]::UTF8)
            $rawJson = $reader.ReadToEnd()
            $reader.Dispose()
        } else {
            $rawJson = $webResp.Content
        }
        $release = $rawJson | ConvertFrom-Json
    } catch {
        Write-Err "无法连接到 GitHub：$($_.Exception.Message)"
        Write-Warn "如当前网络访问 GitHub 受限，可开启代理后重试，或前往 Nexus Mods 手动/用 Vortex 更新："
        Write-Info "Nexus Mods: https://www.nexusmods.com/stardewvalley/mods/57335"
        Write-Info "GitHub:     https://github.com/YuverlAst/PocketJunimo/releases/latest"
        return
    }

    $remoteTag = [string]$release.tag_name
    $remoteVerStr = $remoteTag.TrimStart("v", "V")
    $remoteVerObj = $null
    [Version]::TryParse($remoteVerStr, [ref]$remoteVerObj) | Out-Null

    $asset = $release.assets | Where-Object { $_.name -like "PocketJunimo-*-Win.zip" } | Select-Object -First 1
    if ($null -eq $asset) {
        $asset = $release.assets | Where-Object { $_.name -like "*.zip" } | Select-Object -First 1
    }

    Write-Ok "GitHub 最新版本：v$remoteVerStr"
    if ($null -ne $localVerObj -and $null -ne $remoteVerObj -and $localVerObj -ge $remoteVerObj) {
        Write-Ok "你当前的随身祝尼魔（v$localVerStr）已是最新版本，无需更新！"
        return
    }

    if ($checkOnly) {
        Write-Info "检测到新版本 v$remoteVerStr，交互运行脚本选 [6] 即可一键更新。"
        return
    }

    if ($null -eq $asset) {
        Write-Warn "最新版本未附带压缩包，请前往网页查看：$($release.html_url)"
        return
    }

    if ([string]::IsNullOrWhiteSpace($gameDir) -or -not (Test-Path $gameDir)) {
        $gameDir = Select-CustomGameDir
        if (-not $gameDir) { return }
        $targetDir = Join-Path $gameDir "Mods\PocketJunimo"
    }

    $confirm = Read-Host "  发现新版本 v$remoteVerStr，是否立刻自动下载并更新（保留 config.json）？(Y/N，默认 Y)"
    if ($confirm -match "^[nN]") {
        Write-Info "已取消更新。"
        return
    }

    if (Test-GameRunning) {
        Write-Warn "检测到《星露谷物语》正在运行，请先退出游戏再按回车继续（输入 Q 取消）。"
        $ans = Read-Host "  确认已退出游戏后按回车继续"
        if ($ans -match "^[qQ]" -or (Test-GameRunning)) {
            Write-Err "游戏仍在运行，已取消更新。"
            return
        }
    }

    $tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("PocketJunimoUpdate_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
    $zipFile  = Join-Path $tempRoot $asset.name
    $extDir   = Join-Path $tempRoot "extracted"
    New-Item -ItemType Directory -Path $extDir -Force | Out-Null

    try {
        Write-Info "正在下载 $($asset.name)..."
        $dlParams = @{
            Uri             = $asset.browser_download_url
            OutFile         = $zipFile
            Headers         = @{ "User-Agent" = "PocketJunimo-Updater" }
            TimeoutSec      = 60
            UseBasicParsing = $true
            ErrorAction     = "Stop"
        }
        if ($proxyUrl) { $dlParams["Proxy"] = $proxyUrl }
        Invoke-WebRequest @dlParams

        Write-Info "正在解压并安全覆盖升级..."
        Expand-Archive -Path $zipFile -DestinationPath $extDir -Force

        $newModDir = Join-Path $extDir "PocketJunimo"
        if (-not (Test-Path (Join-Path $newModDir "PocketJunimo.dll"))) {
            throw "下载的压缩包结构异常，未找到 PocketJunimo.dll。"
        }

        $backupConfig = $null
        $cfgPath = Join-Path $targetDir "config.json"
        if (Test-Path $cfgPath) {
            $backupConfig = [System.IO.File]::ReadAllText($cfgPath, [System.Text.Encoding]::UTF8)
        }
        if (-not (Test-Path $targetDir)) { New-Item -ItemType Directory -Path $targetDir -Force | Out-Null }

        Copy-Item -Path (Join-Path $newModDir "PocketJunimo.dll") -Destination $targetDir -Force
        Copy-Item -Path (Join-Path $newModDir "manifest.json") -Destination $targetDir -Force
        if (Test-Path (Join-Path $newModDir "assets")) {
            $dstAssets = Join-Path $targetDir "assets"
            if (-not (Test-Path $dstAssets)) { New-Item -ItemType Directory -Path $dstAssets -Force | Out-Null }
            Copy-Item -Path (Join-Path $newModDir "assets\*") -Destination $dstAssets -Recurse -Force
        }

        # 同步刷新内置安装向导本身
        if (Test-Path (Join-Path $extDir "一键安装与配置.bat")) {
            Copy-Item -Path (Join-Path $extDir "一键安装与配置.bat") -Destination $targetDir -Force
        }
        if (Test-Path (Join-Path $extDir "tools\PocketJunimoInstaller.ps1")) {
            $dstTools = Join-Path $targetDir "tools"
            if (-not (Test-Path $dstTools)) { New-Item -ItemType Directory -Path $dstTools -Force | Out-Null }
            Copy-Item -Path (Join-Path $extDir "tools\PocketJunimoInstaller.ps1") -Destination $dstTools -Force
        }

        if ($null -ne $backupConfig) {
            $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
            [System.IO.File]::WriteAllText($cfgPath, $backupConfig, $utf8NoBom)
        }

        Write-Ok "已成功在线更新到 v$remoteVerStr！你的 config.json（API Key 与关注人物）已完整保留。"
    } catch {
        Write-Err "在线更新失败：$($_.Exception.Message)"
        Write-Info "你也可以手动下载最新包后用 [1] 覆盖升级：https://github.com/YuverlAst/PocketJunimo/releases/latest"
    } finally {
        if (Test-Path $tempRoot) { Remove-Item -Path $tempRoot -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

function Invoke-UninstallMod([string]$gameDir) {
    if ([string]::IsNullOrWhiteSpace($gameDir) -or -not (Test-Path $gameDir)) {
        Write-Err "游戏目录不存在：$gameDir"
        return
    }

    $modsDir   = Join-Path $gameDir "Mods"
    $targetDir = Join-Path $modsDir "PocketJunimo"
    $legacyDir = Join-Path $modsDir "PelicanPocket"
    $hasNew    = Test-Path $targetDir
    $hasLegacy = Test-Path $legacyDir

    if (-not $hasNew -and -not $hasLegacy) {
        Write-Info "当前游戏目录下未安装 PocketJunimo，无需卸载。"
        return
    }

    Write-Host ""
    Write-Host "---------------- 卸载随身祝尼魔 (PocketJunimo) ----------------" -ForegroundColor Cyan
    if ($hasNew)    { Write-Info "将移除目录：$targetDir" }
    if ($hasLegacy) { Write-Info "同时发现旧版残留：$legacyDir" }
    Write-Info "说明：仅删除本 Mod 文件夹，绝不影响你的游戏存档、SMAPI 或其他 Mod。"
    Write-Host ""

    $confirm = Read-Host "  确认卸载吗？(Y/N，默认 N)"
    if ($confirm -notmatch "^[yY]") {
        Write-Info "已取消卸载。"
        return
    }

    if (Test-GameRunning) {
        Write-Warn "检测到《星露谷物语》正在运行，请先退出游戏再按回车继续（输入 Q 取消）。"
        $ans = Read-Host "  确认已退出游戏后按回车继续"
        if ($ans -match "^[qQ]" -or (Test-GameRunning)) {
            Write-Err "游戏仍在运行，已取消卸载。"
            return
        }
    }

    $cfgToBackup = if (Test-Path (Join-Path $targetDir "config.json")) {
        Join-Path $targetDir "config.json"
    } elseif (Test-Path (Join-Path $legacyDir "config.json")) {
        Join-Path $legacyDir "config.json"
    } else { "" }

    if ($cfgToBackup) {
        $backupAns = Read-Host "  是否先将你的 config.json（含 API Key 与关注人物）备份到桌面？(Y/N，默认 N)"
        if ($backupAns -match "^[yY]") {
            $desktop = [Environment]::GetFolderPath("Desktop")
            $backupDst = Join-Path $desktop "PocketJunimo-config-backup.json"
            Copy-Item -Path $cfgToBackup -Destination $backupDst -Force
            Write-Ok "已备份配置到：$backupDst"
        }
    }

    if ($hasNew) {
        Remove-Item -Path $targetDir -Recurse -Force
        Write-Ok "已干净移除：$targetDir"
    }
    if ($hasLegacy) {
        Remove-Item -Path $legacyDir -Recurse -Force
        Write-Ok "已一并清理旧版目录：$legacyDir"
    }
    Write-Ok "卸载完成！感谢使用随身祝尼魔。"
}

function Show-EnvironmentStatus([string]$gameDir) {
    Write-Host ""
    Write-Host "---------------- 环境与安装状态自检 ----------------" -ForegroundColor Cyan
    $srcDir = Find-ModSourceDir
    Write-Info ("安装包源目录：{0}" -f $(if ($srcDir) { $srcDir } else { "未找到" }))
    Write-Info ("检测游戏目录：{0}" -f $(if ($gameDir) { $gameDir } else { "未自动检测到（可用自定义安装指定）" }))

    if ($gameDir -and (Test-Path $gameDir)) {
        $hasSmapi = Test-Path (Join-Path $gameDir "StardewModdingAPI.exe")
        $hasGmcm  = Test-Path (Join-Path $gameDir "Mods\GenericModConfigMenu")
        $modDir   = Join-Path $gameDir "Mods\PocketJunimo"
        $modVer   = "未安装"
        if (Test-Path (Join-Path $modDir "manifest.json")) {
            try {
                $mf = Get-Content (Join-Path $modDir "manifest.json") -Raw -Encoding UTF8 | ConvertFrom-Json
                $modVer = "已安装 v$($mf.Version)"
            } catch { $modVer = "已安装" }
        }
        if ($hasSmapi) { Write-Ok "SMAPI：已安装" } else { Write-Warn "SMAPI：未安装（https://smapi.io）" }
        if ($hasGmcm)  { Write-Ok "GMCM：已安装" }  else { Write-Warn "GMCM：未安装（可选，推荐安装）" }
        Write-Info "PocketJunimo 状态：$modVer"

        $cfgPath = Join-Path $modDir "config.json"
        if (Test-Path $cfgPath) {
            $cfg = Get-OrCreateConfig $cfgPath
            Write-Info ("外观设置：主题={0} | 停靠={1} | 字号={2} | 宽度={3}" -f $cfg["UiThemePreset"], $cfg["UiPanelDock"], $cfg["UiFontSizePreset"], $cfg["UiPanelWidth"])
            Write-Info ("AI 参谋：启用={0} | 服务商={1} | 密钥={2}" -f $cfg["AiEnabled"], $cfg["AiProvider"], (Mask-Secret $cfg["AiApiKey"]))
        } else {
            Write-Info "配置文件：尚未生成（首次启动游戏或运行配置向导后自动创建）"
        }
    }

    $sysProxy = Get-WindowsSystemProxy
    Write-Info ("Windows 系统代理：{0}" -f $(if ($sysProxy) { $sysProxy } else { "未开启" }))
}

# -----------------------------------------------------------------------------
# 主入口
# -----------------------------------------------------------------------------
Write-Banner
$detectedGameDir = Find-StardewGameDir

if ($SelfCheck) {
    Show-EnvironmentStatus $detectedGameDir
    exit 0
}
if ($CheckUpdate) {
    Invoke-OnlineUpdate -gameDir $detectedGameDir -checkOnly $true
    exit 0
}

while ($true) {
    Write-Host ""
    if ($detectedGameDir) {
        $installedVer = "未安装"
        $mfPath = Join-Path $detectedGameDir "Mods\PocketJunimo\manifest.json"
        if (Test-Path $mfPath) {
            try { $installedVer = "v" + ((Get-Content $mfPath -Raw -Encoding UTF8 | ConvertFrom-Json).Version) } catch { $installedVer = "已安装" }
        }
        Write-Host "  当前游戏目录：$detectedGameDir" -ForegroundColor DarkCyan
        Write-Host "  当前本地版本：$installedVer" -ForegroundColor DarkCyan
    } else {
        Write-Host "  当前游戏目录：未自动找到（请选择 [2] 自定义安装）" -ForegroundColor Yellow
    }
    Write-Host ""
    Write-Host "  [1] 快速安装 / 升级 Mod（推荐小白 · 自动找目录并保留旧配置）" -ForegroundColor Green
    Write-Host "  [2] 自定义安装（手动选择游戏目录 / 可选重置配置）"
    Write-Host "  [3] 配置 AI 深度参谋 + 一键测试连接"
    Write-Host "  [4] 快速自定义外观（主题配色 / 左右停靠 / 字号 / 晨间推送）"
    Write-Host "  [5] 检查并一键在线更新（自动从 GitHub 拉取最新版）" -ForegroundColor Cyan
    Write-Host "  [6] 卸载随身祝尼魔（干净移除，可选备份配置）" -ForegroundColor DarkYellow
    Write-Host "  [0] 退出"
    Write-Host ""

    $op = Read-Host "  请输入数字并回车"
    switch ($op) {
        "1" {
            if (-not $detectedGameDir) {
                $detectedGameDir = Select-CustomGameDir
            }
            if ($detectedGameDir -and (Invoke-InstallMod -gameDir $detectedGameDir -keepExistingConfig $true)) {
                Write-Info "本地功能已可直接免费使用；如需配置 AI 参谋或外观，在下方选 [3]/[4] 即可。"
            }
        }
        "2" {
            $customDir = Select-CustomGameDir
            if ($customDir) {
                $detectedGameDir = $customDir
                $keep = Read-Host "  如果已有旧配置，是否保留原 API Key 与关注人物？(Y/N，默认 Y)"
                $keepBool = ($keep -notmatch "^[nN]")
                if (Invoke-InstallMod -gameDir $detectedGameDir -keepExistingConfig $keepBool) {
                    Write-Info "安装完成；如需配置 AI 参谋或外观，在下方选 [3]/[4] 即可。"
                }
            }
        }
        "3" {
            if (-not $detectedGameDir) { $detectedGameDir = Select-CustomGameDir }
            if ($detectedGameDir) { Invoke-AiWizard $detectedGameDir }
        }
        "4" {
            if (-not $detectedGameDir) { $detectedGameDir = Select-CustomGameDir }
            if ($detectedGameDir) { Invoke-UiQuickConfig $detectedGameDir }
        }
        "5" {
            Invoke-OnlineUpdate -gameDir $detectedGameDir -checkOnly $false
        }
        "6" {
            if (-not $detectedGameDir) { $detectedGameDir = Select-CustomGameDir }
            if ($detectedGameDir) { Invoke-UninstallMod $detectedGameDir }
        }
        "0" {
            Write-Host "  祝你在鹈鹕镇玩得开心！" -ForegroundColor Green
            break
        }
        default {
            Write-Warn "无效选项，请输入 0~6。"
        }
    }
    if ($op -eq "0") { break }
}
