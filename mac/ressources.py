#!/usr/bin/env python3
"""Prépare les ressources du Mac à partir des sources Windows : mêmes icônes, formules, symboles et schémas."""
import json, pathlib, re, shutil, sys
ici = pathlib.Path(__file__).resolve().parent; racine = ici.parent; sortie = pathlib.Path(sys.argv[1]); sortie.mkdir(parents=True, exist_ok=True)
icones = dict(re.findall(r'\{ "(\w+)", "([^"]+)" \}', (racine / 'src/IconData.cs').read_text('utf-8-sig')))
lib = (racine / 'src/Library.cs').read_text('utf-8-sig')
formules = [list(m) for m in re.findall(r'new\[\] \{ "([^"]+)", "([^"]+)", @"([^"]+)" \}', lib)]
modeles = [list(m) for m in re.findall(r'new\[\] \{ "([^"]+)", @"([^"]+)" \}', lib)]
symboles = re.findall(r'^\s+"([^"|]+\|[^"]+)",', lib, re.M)
assert len(icones) > 40 and len(formules) == 55 and len(modeles) > 25 and len(symboles) >= 7, (len(icones), len(formules), len(modeles), len(symboles))
(sortie / 'donnees.json').write_text(json.dumps(dict(icones=icones, formules=formules, modeles=modeles, symboles=symboles), ensure_ascii=False), 'utf-8')
shutil.copytree(racine / 'assets/schemas', sortie / 'schemas', dirs_exist_ok=True)
for f in ('logo.png', 'logo_small.png'): shutil.copy(racine / 'assets' / f, sortie / f)
shutil.copy(ici / 'formules.js', sortie / 'formules.js')
print('ressources :', len(icones), 'icônes,', len(formules), 'formules,', len(symboles), 'familles de symboles')
