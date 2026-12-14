<#
    音量卫士 · 一键构建脚本

    用法：在 PowerShell 里进入本目录，执行
        .\build.ps1

    它会做三件事：
        1. 编译整个解决方案
        2. 跑单元测试
        3. 把可运行的文件复制到 dist\VolumeGuard\

    加 -SkipTests 可以跳过测试（比如只想快速看编译结果）。
#>

[CmdletBinding()]
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$workspaceRoot = Split-Path -Parent $projectRoot
$tools = Join-Path $workspaceRoot '_tools'
$dotnet = Join-Path $tools 'dotnet\dotnet.exe'

# 优先用项目旁边的便携 SDK（开发机），没有就用系统已装的 dotnet。
if (-not (Test-Path $dotnet)) {
    $dotnet = 'dotnet'
}

if (-not (Get-Command $dotnet -ErrorAction SilentlyContinue)) {
    throw "找不到 .NET SDK。请先安装 .NET SDK 8（https://dotnet.microsoft.com/download）。"
}

# 如果存在便携工具目录，就把缓存和临时文件都指向它，避免占用系统盘。
if (Test-Path $tools) {
    $env:DOTNET_CLI_HOME = Join-Path $tools 'dotnet-home'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $env:NUGET_PACKAGES = Join-Path $tools 'nuget\packages'
    $env:NUGET_HTTP_CACHE_PATH = Join-Path $tools 'nuget\http-cache'
    $env:TMP = Join-Path $tools 'temp'
    $env:TEMP = Join-Path $tools 'temp'
    New-Item -ItemType Directory -Force -Path $env:TMP | Out-Null
}

# ---------------------------------------------------------------------------
# 1. 编译
# ---------------------------------------------------------------------------
Write-Host '[1/3] 编译...' -ForegroundColor Cyan
& $dotnet build (Join-Path $projectRoot 'VolumeGuard.sln') -c Release
if ($LASTEXITCODE -ne 0) {
    throw '编译失败，请查看上面的错误信息。'
}

# ---------------------------------------------------------------------------
# 2. 测试（用 xunit 自带的控制台运行器，不依赖 Visual Studio）
# ---------------------------------------------------------------------------
if (-not $SkipTests) {
    Write-Host '[2/3] 单元测试...' -ForegroundColor Cyan

    $runner = Join-Path $tools 'nuget\packages\xunit.runner.console\2.4.2\tools\net472\xunit.console.exe'
    $testDll = Join-Path $projectRoot 'tests\VolumeGuard.Tests\bin\Release\net48\VolumeGuard.Tests.dll'

    if (-not (Test-Path $runner)) {
        throw "找不到测试运行器：$runner"
    }

    & $runner $testDll -noshadow
    if ($LASTEXITCODE -ne 0) {
        throw '测试失败，请查看上面的失败用例。'
    }
}
else {
    Write-Host '[2/3] 已跳过测试。' -ForegroundColor Yellow
}

# ---------------------------------------------------------------------------
# 3. 复制到 dist
# ---------------------------------------------------------------------------
Write-Host '[3/3] 整理输出目录...' -ForegroundColor Cyan

$dist = Join-Path $projectRoot 'dist\VolumeGuard'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

# 只清理旧的程序文件，保留用户的配置目录和快捷方式脚本。
Get-ChildItem $dist -File |
    Where-Object { $_.Name -notlike 'CreateShortcuts.*' -and $_.Name -notlike 'SetAutoStart-*' } |
    Remove-Item -Force
Get-ChildItem $dist -Directory |
    Where-Object { $_.Name -ne 'VolumeGuard-data' } |
    Remove-Item -Recurse -Force

$buildOutput = Join-Path $projectRoot 'src\VolumeGuard.App\bin\Release\net48'
Copy-Item (Join-Path $buildOutput '*') $dist -Recurse -Force

Write-Host ''
Write-Host "构建完成：$dist\VolumeGuard.exe" -ForegroundColor Green
