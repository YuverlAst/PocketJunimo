<#
.SYNOPSIS
    一键构建 PocketJunimo 纯净发布包（含一键安装器、Mod 本体、README、LICENSE），并自动执行隐私安全检查。
#>
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ManifestPath = Join-Path $RepoRoot "manifest.json"
$Manifest = Get-Content -Path $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$Version = [string]$Manifest.Version

Write-Host "[1/4] 运行单元测试与 $Configuration 构建..." -ForegroundColor Cyan
Push-Location $RepoRoot
try {
    dotnet test tests\PocketJunimo.Tests\PocketJunimo.Tests.csproj --nologo
    if ($LASTEXITCODE -ne 0) { throw "单元测试失败，已中止打包。" }

    dotnet build PocketJunimo.csproj -c $Configuration -p:EnableModDeploy=false --nologo
    if ($LASTEXITCODE -ne 0) { throw "项目构建失败，已中止打包。" }
} finally {
    Pop-Location
}

$BuildOut = Join-Path $RepoRoot "bin\$Configuration\net6.0"
$DistRoot = Join-Path $RepoRoot "dist"
$StageName = "PocketJunimo-v$Version"
$StageDir = Join-Path $DistRoot $StageName
$ZipPath  = Join-Path $DistRoot "$StageName-Win.zip"

Write-Host "[2/4] 组装开箱即用发布目录：$StageDir" -ForegroundColor Cyan
if (Test-Path $StageDir) { Remove-Item -Path $StageDir -Recurse -Force }
if (Test-Path $ZipPath)  { Remove-Item -Path $ZipPath -Force }
New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

$ModStage = Join-Path $StageDir "PocketJunimo"
$ToolsStage = Join-Path $StageDir "tools"
New-Item -ItemType Directory -Path $ModStage -Force | Out-Null
New-Item -ItemType Directory -Path $ToolsStage -Force | Out-Null

# 复制 Mod 本体（绝不包含 config.json）
Copy-Item -Path (Join-Path $BuildOut "PocketJunimo.dll") -Destination $ModStage -Force
Copy-Item -Path $ManifestPath -Destination $ModStage -Force
$AssetsSrc = Join-Path $BuildOut "assets"
if (Test-Path $AssetsSrc) {
    Copy-Item -Path $AssetsSrc -Destination $ModStage -Recurse -Force
}

# 复制一键安装脚本与说明文档
Copy-Item -Path (Join-Path $RepoRoot "tools\一键安装与配置.bat") -Destination $StageDir -Force
Copy-Item -Path (Join-Path $RepoRoot "tools\PocketJunimoInstaller.ps1") -Destination $ToolsStage -Force
Copy-Item -Path (Join-Path $RepoRoot "README.md") -Destination $StageDir -Force
if (Test-Path (Join-Path $RepoRoot "README.en.md")) {
    Copy-Item -Path (Join-Path $RepoRoot "README.en.md") -Destination $StageDir -Force
}
Copy-Item -Path (Join-Path $RepoRoot "LICENSE") -Destination $StageDir -Force

Write-Host "[3/4] 隐私安全核验（严禁包含 config.json 或密钥）..." -ForegroundColor Cyan
$leakedConfigs = Get-ChildItem -Path $StageDir -Recurse -Filter "config.json" -ErrorAction SilentlyContinue
if ($leakedConfigs) {
    throw "安全检查失败：发布目录中意外包含 config.json！"
}

Write-Host "[4/4] 生成发布压缩包：$ZipPath" -ForegroundColor Cyan
Compress-Archive -Path (Join-Path $StageDir "*") -DestinationPath $ZipPath -CompressionLevel Optimal

Write-Host ""
Write-Host "发布包构建成功！" -ForegroundColor Green
Write-Host "  目录预览：$StageDir" -ForegroundColor Gray
Write-Host "  压缩包：  $ZipPath" -ForegroundColor Green
