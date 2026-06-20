#!/usr/bin/env bash
set -euo pipefail

CONFIG=Release
RUNTIME=win-x64
OUTDIR=dist
EXE="$OUTDIR/Budget.exe"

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
