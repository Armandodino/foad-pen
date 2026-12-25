#!/usr/bin/env python3
# Ouvre UNE salle d'essai avec le plugin. Les autres classes ne changent pas. La cle de BigBlueButton n'est jamais affichee.
import hashlib, json, re, subprocess, sys, time, urllib.request
from urllib.parse import urlencode, quote
import xml.etree.ElementTree as ET
def prop(cle):
    for f in ("/etc/bigbluebutton/bbb-web.properties", "/usr/share/bbb-web/WEB-INF/classes/bigbluebutton.properties"):
        try:
            for l in open(f, encoding="utf8", errors="replace"):
                m = re.match(r"\s*" + re.escape(cle) + r"\s*=\s*(\S.*)", l)
                if m: return m.group(1).strip()
        except OSError: pass
    sys.exit("Reglage introuvable : " + cle)
def lire(u):
    with urllib.request.urlopen(u, timeout=30) as r: return r.status, r.read()
base = prop("bigbluebutton.web.serverURL").rstrip("/")
cle = prop("securitySalt")
def api(appel, p):
    q = urlencode(p, quote_via=quote); return "%s/bigbluebutton/api/%s?%s&checksum=%s" % (base, appel, q, hashlib.sha256((appel + q + cle).encode()).hexdigest())
if "--en-cours" in sys.argv:          # nombre de classes ouvertes avec au moins une personne
    r = ET.fromstring(lire(api("getMeetings", {}))[1])
    if r.findtext("returncode") != "SUCCESS": sys.exit("BigBlueButton refuse la demande : %s" % r.findtext("message"))
    print(sum(1 for m in r.iter("meeting") if int(m.findtext("participantCount") or 0) > 0)); sys.exit()
manifeste = base + "/plugins/ujlog-suivi/manifest.json"
try:
    m = json.loads(lire(manifeste)[1]); taille = len(lire(manifeste.replace("manifest.json", m["javascriptEntrypointUrl"]))[1])
    print("Plugin %s %s en ligne (%d Ko)" % (m["name"], m.get("version", ""), taille // 1024))
except Exception as e:
    sys.exit("Le plugin n'est pas lisible a l'adresse %s : %s" % (manifeste, e))
if "--verifier" in sys.argv:
    print("Installe, pas encore active dans les classes. Pour l'essai : python3 %s" % sys.argv[0]); sys.exit()
sid = "ujlog-essai-suivi-%d" % time.time()
r = ET.fromstring(lire(api("create", {"meetingID": sid, "name": "Essai notifications", "record": "false", "duration": "60", "pluginManifests": json.dumps([{"url": manifeste}])}))[1])
if r.findtext("returncode") != "SUCCESS": sys.exit("Creation refusee : %s" % r.findtext("message"))
time.sleep(4)
for s in ("bbb-web", "bbb-apps-akka"):
    j = subprocess.run(["journalctl", "-u", s, "--since", "-20 sec", "--no-pager", "-o", "cat"], capture_output=True, text=True).stdout
    for l in j.splitlines():
        if re.search("plugin", l, re.I) and re.search("cannot|error|fail|malformed", l, re.I): print("ALERTE", s, ":", l.replace(cle, "****")[:300])
print("\nSalle d'essai ouverte (60 minutes au plus).\n")
for nom, role, t in (("Enseignant Essai", "MODERATOR", "ENSEIGNANT (Chrome ou Edge, sur l'ordinateur)"), ("KOUAME Awa", "VIEWER", "ETUDIANT 1 (telephone ou fenetre privee)"), ("YAO Serge", "VIEWER", "ETUDIANT 2 (facultatif)")):
    print(t + " :\n" + api("join", {"meetingID": sid, "fullName": nom, "role": role, "redirect": "true"}) + "\n")
