#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT_DIR="${1:-$SCRIPT_DIR/publish}"

if [[ -n "${DOTNET_BIN:-}" ]]; then
    DOTNET="$DOTNET_BIN"
elif [[ -x "$HOME/.dotnet/dotnet" ]]; then
    DOTNET="$HOME/.dotnet/dotnet"
else
    DOTNET="dotnet"
fi

echo "==> Using $("$DOTNET" --version) ($DOTNET)"
echo "==> Running unit tests..."
"$DOTNET" run --project "$SCRIPT_DIR/tests/PotassiumLauncher.Tests/PotassiumLauncher.Tests.csproj" -c Release

echo "==> Publishing self-contained single-file win-x64 PotassiumLauncher.exe..."
"$DOTNET" publish "$SCRIPT_DIR/src/PotassiumLauncher/PotassiumLauncher.csproj" \
    -c Release \
    -r win-x64 \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true \
    -p:EnableWindowsTargeting=true \
    -p:DebugType=none \
    -p:DebugSymbols=false \
    -o "$OUT_DIR"

EXE_PATH="$OUT_DIR/PotassiumLauncher.exe"
if [[ ! -f "$EXE_PATH" ]]; then
    echo "ERROR: Expected $EXE_PATH was not produced." >&2
    exit 1
fi

ls -lh "$EXE_PATH"
echo "==> Done: $EXE_PATH"
