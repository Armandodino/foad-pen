# Plugin BigBlueButton 3.0 : alertes à l'écran

Envoie à la bulle de Foad Pen, sur le PC de l'enseignant, les mains levées, les prises de parole et les messages du chat public. Chargé dans toutes les pages, il ne s'active que pour les modérateurs et le présentateur. Sans Foad Pen, il utilise les notifications du navigateur.

Sends raised hands, speakers and public chat messages to the Foad Pen bubble on the teacher's PC (`ws://127.0.0.1:47615`). Active only for moderators and the presenter; falls back to browser notifications.

```
npm ci && npx webpack --mode production     # dist/UjlogSuiviClasse.js
```

Sur le serveur, placer `serveur/` et un dossier `plugin/` contenant `UjlogSuiviClasse.js` et `manifest.json`, puis :

- `installer.sh` dépose les fichiers, sans rien activer ;
- `essai.py` ouvre une salle d'essai ;
- `activer.sh` active le plugin dans toutes les classes, `activer.sh --annuler` le retire.

La bulle n'accepte que les sites du réglage `classe_sites` (`%APPDATA%\FoadPen\reglages.txt`), par défaut la classe virtuelle de la FOAD UJLoG. Une autre école y met l'adresse de son serveur BigBlueButton.
