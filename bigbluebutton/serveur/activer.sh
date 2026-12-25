#!/bin/bash
# Active (ou retire) les alertes a l'ecran dans TOUTES les classes BigBlueButton.
#   bash activer.sh            active, si aucune classe n'est en cours
#   bash activer.sh --annuler  remet comme avant
# Seul le service web (bbb-web) redemarre : environ une minute. Greenlight, HAProxy et les enregistrements ne sont pas touches.
set -u
F=/etc/bigbluebutton/bbb-web.properties; ICI=$(cd "$(dirname "$0")" && pwd)
[ -f "$F" ] || { echo "$F introuvable : arret."; exit 1; }
BASE=$(grep -hE '^bigbluebutton.web.serverURL *=' "$F" /usr/share/bbb-web/WEB-INF/classes/bigbluebutton.properties | head -1 | sed 's/^[^=]*= *//; s/ *$//; s#/$##')
en_cours() { python3 "$ICI/essai.py" --en-cours; }
N=$(en_cours) || { echo "BigBlueButton ne repond pas : arret, rien n'a change."; exit 1; }
[ "$N" = 0 ] || { echo "$N classe(s) en cours : arret, rien n'a change. Relance quand plus personne n'est en ligne."; exit 1; }
if [ "${1:-}" != --annuler ]; then
  python3 "$ICI/essai.py" --verifier >/dev/null || { echo "Le plugin n'est pas en ligne : lance d'abord installer.sh."; exit 1; }
  grep -qE '^pluginManifests *= *.+ujlog-suivi' "$F" && { echo "Deja actif."; exit 0; }
  grep -qE '^pluginManifests *= *[^ ]' "$F" && { echo "D'autres plugins sont deja declares dans $F : arret, a completer a la main."; exit 1; }
fi
S="$F.avant-ujlog-suivi-$(date +%Y%m%d-%H%M%S)"; cp -a "$F" "$S"
T=$(mktemp); grep -vE '^pluginManifests *=' "$F" > "$T"
[ "${1:-}" = --annuler ] || printf '\npluginManifests=[{"url":"%s/plugins/ujlog-suivi/manifest.json"}]\n' "$BASE" >> "$T"
cat "$T" > "$F"; rm -f "$T"           # garde le proprietaire et les droits du fichier
relancer() { systemctl restart bbb-web; for i in $(seq 1 40); do sleep 3; en_cours >/dev/null 2>&1 && return 0; done; return 1; }
echo "Redemarrage du service web de BigBlueButton (une minute environ)..."
if relancer; then
  [ "${1:-}" = --annuler ] && echo "OK : alertes retirees des nouvelles classes." || echo "OK : alertes actives dans toutes les nouvelles classes."
else
  echo "Le service ne repond pas : ancienne configuration remise."; cat "$S" > "$F"
  relancer && echo "BigBlueButton est revenu comme avant." || { echo "BigBlueButton ne repond toujours pas. Regarde : journalctl -u bbb-web -n 50"; exit 1; }
  exit 1
fi
echo "Sauvegarde : $S"
