#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DIST_DIR="$ROOT_DIR/dist"
TS_STAGE_DIR="$DIST_DIR/staging-thunderstore"
MANUAL_STAGE_DIR="$DIST_DIR/staging-manual"
PLUGIN_DLL="$ROOT_DIR/src/ArtifactOfCoexistence/bin/Release/netstandard2.1/ArtifactOfCoexistence.dll"
VERSION="$(jq -r '.version_number' "$ROOT_DIR/Thunderstore/manifest.json")"
TOP_DIR_NAME="BlastFurnace1290-VoidCoexistence"
INNER_PLUGIN_DIR="VoidCoexistence"
TS_ZIP_PATH="$DIST_DIR/BlastFurnace1290-VoidCoexistence-${VERSION}.zip"
MANUAL_ZIP_PATH="$DIST_DIR/BlastFurnace1290-VoidCoexistence-${VERSION}-ManualInstall.zip"

dotnet build "$ROOT_DIR/src/ArtifactOfCoexistence/ArtifactOfCoexistence.csproj" -c Release
dotnet test "$ROOT_DIR/tests/ArtifactOfCoexistence.Tests/ArtifactOfCoexistence.Tests.csproj" -c Release

# 1. Official Thunderstore / r2modman package (manifest.json, icon.png, README.md at zip root)
rm -rf "$TS_STAGE_DIR"
mkdir -p "$TS_STAGE_DIR/plugins"

cp "$PLUGIN_DLL" "$TS_STAGE_DIR/plugins/ArtifactOfCoexistence.dll"
cp "$ROOT_DIR/Thunderstore/manifest.json" "$TS_STAGE_DIR/manifest.json"
cp "$ROOT_DIR/Thunderstore/icon.png" "$TS_STAGE_DIR/icon.png"
cp "$ROOT_DIR/Thunderstore/CHANGELOG.md" "$TS_STAGE_DIR/CHANGELOG.md"
cp "$ROOT_DIR/Thunderstore/README.md" "$TS_STAGE_DIR/README.md"

# 2. Manual BepInEx/plugins drop-in archive (BlastFurnace1290-VoidCoexistence/ folder at zip root)
rm -rf "$MANUAL_STAGE_DIR"
mkdir -p "$MANUAL_STAGE_DIR/$TOP_DIR_NAME/$INNER_PLUGIN_DIR"

cp "$PLUGIN_DLL" "$MANUAL_STAGE_DIR/$TOP_DIR_NAME/$INNER_PLUGIN_DIR/ArtifactOfCoexistence.dll"
cp "$ROOT_DIR/Thunderstore/manifest.json" "$MANUAL_STAGE_DIR/$TOP_DIR_NAME/manifest.json"
cp "$ROOT_DIR/Thunderstore/icon.png" "$MANUAL_STAGE_DIR/$TOP_DIR_NAME/icon.png"
cp "$ROOT_DIR/Thunderstore/CHANGELOG.md" "$MANUAL_STAGE_DIR/$TOP_DIR_NAME/CHANGELOG.md"
cp "$ROOT_DIR/Thunderstore/README.md" "$MANUAL_STAGE_DIR/$TOP_DIR_NAME/README.md"

rm -f "$TS_ZIP_PATH" "$MANUAL_ZIP_PATH"
python3 - "$TS_STAGE_DIR" "$TS_ZIP_PATH" "$MANUAL_STAGE_DIR" "$MANUAL_ZIP_PATH" <<'PYEOF'
import os, sys, zipfile

def build_zip(stage_dir, zip_path):
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for root, _, files in os.walk(stage_dir):
            for fname in sorted(files):
                full = os.path.join(root, fname)
                arc = os.path.relpath(full, stage_dir)
                zf.write(full, arc)

build_zip(sys.argv[1], sys.argv[2])
build_zip(sys.argv[3], sys.argv[4])
PYEOF

echo "Packaged Thunderstore archive: $TS_ZIP_PATH"
echo "Packaged ManualInstall archive: $MANUAL_ZIP_PATH"
