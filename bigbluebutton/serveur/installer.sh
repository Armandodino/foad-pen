#!/bin/bash
# Plugin BigBlueButton « alertes à l'écran » : depose les fichiers, SANS l'activer dans les classes et sans aucun redemarrage.
set -u
ICI=$(cd "$(dirname "$0")" && pwd); DEST=/var/www/bigbluebutton-default/assets/plugins/ujlog-suivi
[ -d /var/www/bigbluebutton-default/assets ] || { echo "Dossier des plugins BigBlueButton introuvable : arret, rien n'a change."; exit 1; }
[ -d "$DEST" ] && cp -a "$DEST" "/root/ujlog-suivi.avant-$(date +%Y%m%d-%H%M%S)"
mkdir -p "$DEST" && cp "$ICI"/plugin/* "$DEST"/ && chmod 755 "$(dirname "$DEST")" "$DEST" && chmod 644 "$DEST"/* || { echo "Copie impossible."; exit 1; }
python3 "$ICI/essai.py" --verifier
