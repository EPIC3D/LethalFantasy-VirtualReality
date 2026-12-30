#!/usr/bin/env bash
# Build both projects and lay out the release folder (dist/VirtualReality, BepInEx layout).
# Usage: ./pack.sh [game_dir_to_deploy_to]   (deploy only while the game is closed)
set -euo pipefail
cd "$(dirname "$0")"

ZIP="dist/LethalFantasy-VirtualReality-0.1.3.zip"
if [ -e "$ZIP.sig" ]; then echo "$ZIP is signed already: raise the version."; exit 1; fi

dotnet build src/LethalFantasyVR/LethalFantasyVR.csproj -c Release -nologo -v q
dotnet build src/LethalFantasyVR.Preloader/LethalFantasyVR.Preloader.csproj -c Release -nologo -v q

OUT=dist/VirtualReality
rm -rf "$OUT"
P="$OUT/BepInEx/plugins/VirtualReality"
mkdir -p "$P" "$OUT/BepInEx/patchers/VirtualReality"
cp src/LethalFantasyVR/bin/Release/netstandard2.1/LFVR.dll "$P/"
cp src/LethalFantasyVR/game-versions.txt "$P/"   # read by the Mod Manager
cp lib/Managed/*.dll "$P/"
cp -r lib/RuntimeDeps "$P/"
cp -r licenses "$P/" 2>/dev/null || true
cp src/LethalFantasyVR.Preloader/bin/Release/netstandard2.1/LFVR.Preloader.dll "$OUT/BepInEx/patchers/VirtualReality/"
cp README.md CHANGELOG.md "$OUT/" 2>/dev/null || true
echo "Packed: $OUT"
rm -f "$ZIP"
python -c "import os,sys,zipfile
o,src=sys.argv[1],sys.argv[2]
with zipfile.ZipFile(o,'w',zipfile.ZIP_DEFLATED) as z:
    for r,d,f in os.walk(os.path.join(src,'BepInEx')):
        for n in f:
            a=os.path.join(r,n); z.write(a,os.path.relpath(a,src).replace(os.sep,'/'))
" "$ZIP" "$OUT"
echo "Zipped: $ZIP"

if [ $# -ge 1 ]; then
  if tasklist 2>/dev/null | grep -qi lethalfantasy; then echo "Game is running, not deploying."; exit 1; fi
  cp -r "$OUT/BepInEx" "$1/"
  echo "Deployed to $1"
fi
