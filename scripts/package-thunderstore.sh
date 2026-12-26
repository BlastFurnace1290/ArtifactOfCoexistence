#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DIST_DIR="$ROOT_DIR/dist"
STAGE_DIR="$DIST_DIR/staging"
PLUGIN_DLL="$ROOT_DIR/src/ArtifactOfCoexistence/bin/Release/netstandard2.1/ArtifactOfCoexistence.dll"
VERSION="$(jq -r '.version_number' "$ROOT_DIR/Thunderstore/manifest.json")"
TOP_DIR_NAME="BlastFurnace1290-VoidCoexistence"
INNER_PLUGIN_DIR="VoidCoexistence"
ZIP_PATH="$DIST_DIR/BlastFurnace1290-VoidCoexistence-${VERSION}.zip"

dotnet build "$ROOT_DIR/src/ArtifactOfCoexistence/ArtifactOfCoexistence.csproj" -c Release
dotnet test "$ROOT_DIR/tests/ArtifactOfCoexistence.Tests/ArtifactOfCoexistence.Tests.csproj" -c Release

rm -rf "$STAGE_DIR"
mkdir -p "$STAGE_DIR/$TOP_DIR_NAME/$INNER_PLUGIN_DIR"

cp "$PLUGIN_DLL" "$STAGE_DIR/$TOP_DIR_NAME/$INNER_PLUGIN_DIR/ArtifactOfCoexistence.dll"
cp "$ROOT_DIR/Thunderstore/manifest.json" "$STAGE_DIR/$TOP_DIR_NAME/manifest.json"
cp "$ROOT_DIR/Thunderstore/icon.png" "$STAGE_DIR/$TOP_DIR_NAME/icon.png"
cp "$ROOT_DIR/Thunderstore/CHANGELOG.md" "$STAGE_DIR/$TOP_DIR_NAME/CHANGELOG.md"
cp "$ROOT_DIR/README.md" "$STAGE_DIR/$TOP_DIR_NAME/README.md"

rm -f "$ZIP_PATH"
python3 - "$STAGE_DIR" "$ZIP_PATH" <<'PYEOF'
import os, sys, zipfile
stage_dir, zip_path = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
    for root, _, files in os.walk(stage_dir):
        for fname in sorted(files):
            full = os.path.join(root, fname)
            arc = os.path.relpath(full, stage_dir)
            zf.write(full, arc)
PYEOF

echo "Packaged archive: $ZIP_PATH"
