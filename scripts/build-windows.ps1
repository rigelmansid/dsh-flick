# Build the Windows 10 / 11 tray companion and stage it in the DSH plugin.
# Run from a PowerShell window at the repository root:
#   powershell -ExecutionPolicy Bypass -File .\scripts\build-windows.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '未找到 dotnet。请先安装 .NET SDK 8 或更新版本。'
}

Write-Host '[windows] 构建 DSH Flick Windows 托盘程序…'
dotnet build (Join-Path $root 'windows\DSHFlick\DSHFlick.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw '构建失败' }

$out = Join-Path $root 'windows\DSHFlick\bin\Release\net48'
$dest = Join-Path $root 'plugin\resources\win-x64'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item (Join-Path $out 'DSHFlick.exe') (Join-Path $dest 'DSHFlick.exe') -Force
Copy-Item (Join-Path $out 'DSHFlick.exe.config') (Join-Path $dest 'DSHFlick.exe.config') -Force

Write-Host "[windows] 已复制到 $dest"
Write-Host '[windows] 运行 Windows 核心测试：dotnet run --project windows\tests\DSHFlick.Tests.csproj -c Release'
