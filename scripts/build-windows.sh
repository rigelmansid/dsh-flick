#!/usr/bin/env bash
# Build the Windows 10 / 11 tray companion and stage it in the DSH plugin.
#
# Works on macOS, Linux or Windows (with Git Bash/WSL) as long as the .NET SDK
# is installed. The resulting executable targets .NET Framework 4.8 (included
# in current Windows 10 releases), so no runtime is bundled with the package.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$PROJECT_ROOT"

if ! command -v dotnet >/dev/null 2>&1; then
    echo "错误: 未找到 dotnet。请安装 .NET SDK 8 或更新版本后再试。" >&2
    exit 1
fi

echo "[windows] 构建 DSH Flick Windows 托盘程序…"
dotnet build "$PROJECT_ROOT/windows/DSHFlick/DSHFlick.csproj" -c Release --nologo

OUT="$PROJECT_ROOT/windows/DSHFlick/bin/Release/net48"
DEST="$PROJECT_ROOT/plugin/resources/win-x64"
[[ -f "$OUT/DSHFlick.exe" ]] || { echo "错误: 未找到 $OUT/DSHFlick.exe" >&2; exit 1; }

mkdir -p "$DEST"
cp "$OUT/DSHFlick.exe" "$DEST/DSHFlick.exe"
cp "$OUT/DSHFlick.exe.config" "$DEST/DSHFlick.exe.config"

if command -v file >/dev/null 2>&1; then
    file "$DEST/DSHFlick.exe" | grep -q 'PE32+' || { echo "错误: 产物不是 64 位 Windows 可执行文件" >&2; exit 1; }
fi

echo "[windows] 已复制到 $DEST"
echo "[windows] 运行 Windows 核心测试：dotnet run --project windows/tests/DSHFlick.Tests.csproj -c Release"
