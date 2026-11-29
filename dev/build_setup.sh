#!/bin/bash
# Construit le programme d'installation FoadPen_Setup_<version>.exe (NSIS).
# Utilisable sous Linux (paquet nsis) ou sous Windows avec Git Bash + NSIS.
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION=$(grep -oP 'public const string Version = "\K[0-9.]+' "$ROOT/src/App.cs")
[ $(echo "$VERSION" | tr -cd . | wc -c) -eq 1 ] && VERSION="$VERSION.0"
STAGE="$ROOT/setup/stage"
rm -rf "$STAGE"; mkdir -p "$STAGE/build"
cp "$ROOT"/src/*.cs "$ROOT"/assets/logo.png "$ROOT"/assets/logo_small.png "$ROOT"/assets/FoadPen.ico "$ROOT"/assets/schemas/*.svg "$STAGE/build/"
{
  echo "/nologo /target:winexe /optimize+ /codepage:65001 /out:FoadPen.exe"
  echo "/r:System.dll /r:System.Core.dll /r:System.Xml.dll"
  echo "/resource:logo.png,FoadPen.logo.png"
  echo "/resource:logo_small.png,FoadPen.logo_small.png"
  for f in "$ROOT"/assets/schemas/*.svg; do b=$(basename "$f"); echo "/resource:$b,FoadPen.schemas.$b"; done
  for f in "$ROOT"/src/*.cs; do basename "$f"; done
} > "$STAGE/build/build_sans_icone.rsp"
{ echo "/win32icon:FoadPen.ico"; cat "$STAGE/build/build_sans_icone.rsp"; } > "$STAGE/build/build.rsp"
sed -i 's/$/\r/' "$STAGE/build/"*.rsp
cp "$ROOT/setup/FoadPen.nsi" "$ROOT/setup/welcome.bmp" "$ROOT/setup/header.bmp" "$ROOT/setup/Conditions.txt" "$ROOT/setup/miseajour.url" "$ROOT/assets/FoadPen.ico" "$ROOT/LISEZMOI.txt" "$STAGE/"
cd "$STAGE"
makensis -V2 -DVERSION="$VERSION" FoadPen.nsi
mv "FoadPen_Setup_$VERSION.exe" "$ROOT/setup/"
echo "OK : $ROOT/setup/FoadPen_Setup_$VERSION.exe"
