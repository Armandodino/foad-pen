#!/bin/bash
# Prépare la publication d'une nouvelle version :
#   1) construit FoadPen_Setup_<version>.exe
#   2) écrit le manifeste version.txt (version, adresse, empreinte SHA-256, notes)
# Usage : dev/publier_mise_a_jour.sh "https://raw.githubusercontent.com/Armandodino/foad-pen/main/publication" "Notes"
# Puis : git add publication && git commit && git push  -> tous les postes se mettent à jour.
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BASE="${1:?adresse https du dossier de publication}"
NOTES="${2:-Améliorations et corrections.}"
"$ROOT/dev/build_setup.sh"
VERSION=$(grep -oP 'public const string Version = "\K[0-9.]+' "$ROOT/src/App.cs")
[ $(echo "$VERSION" | tr -cd . | wc -c) -eq 1 ] && VERSION="$VERSION.0"
SETUP="FoadPen_Setup_$VERSION.exe"
mkdir -p "$ROOT/publication"
cp "$ROOT/setup/$SETUP" "$ROOT/publication/"
SHA=$(sha256sum "$ROOT/publication/$SETUP" | cut -d' ' -f1)
cat > "$ROOT/publication/version.txt" <<MAN
# Manifeste de mise à jour de Foad Pen
version=$VERSION
url=${BASE%/}/$SETUP
sha256=$SHA
notes=$NOTES
MAN
echo "À publier dans ${BASE%/}/ : $SETUP et version.txt"
cat "$ROOT/publication/version.txt"
