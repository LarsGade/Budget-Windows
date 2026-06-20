#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

CONFIG=Release
RUNTIME=win-x64
OUTDIR=dist
EXE="$OUTDIR/Budget.exe"
ICON=ikon.ico

if [[ ! -f "$ICON" ]]; then
  echo
  echo "Build failed: $ICON was not found in the project root."
  echo "Place $ICON next to Budget.csproj and run this script again."
  exit 1
fi

rm -rf "$OUTDIR"

echo "Publishing $CONFIG for $RUNTIME..."
dotnet publish Budget.csproj \
  -c "$CONFIG" \
  -r "$RUNTIME" \
  --self-contained true \
  /p:PublishSingleFile=true \
  /p:IncludeNativeLibrariesForSelfExtract=true \
  /p:EnableCompressionInSingleFile=true \
  /p:UseAppHost=true \
  /p:AssemblyName=Budget \
  /p:ApplicationIcon="$ICON" \
  -o "$OUTDIR"

if [[ ! -f "$EXE" ]]; then
  echo
  echo "Build completed, but $EXE was not created."
  echo "Contents of $OUTDIR:"
  find "$OUTDIR" -maxdepth 1 -type f -print
  exit 1
fi

echo
echo "Done. EXE: $EXE"
