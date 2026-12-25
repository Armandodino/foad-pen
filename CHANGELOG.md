# Changelog / Journal des versions

All notable changes to Foad Pen. Every version is built and published by GitHub Actions, and installed copies update themselves in place.

Toutes les évolutions notables de Foad Pen. Chaque version est construite et publiée par GitHub Actions, et les postes installés se mettent à jour d'eux-mêmes.

## 2.6.0 (2026-12-25)

- **Foad Pen for Mac.** The same application now runs on Macs (macOS 13 or later, Intel and Apple Silicon): pen, highlighter, laser, eraser, lasso, shapes, text, formulas, diagrams, 16-page whiteboard, captures, lessons and the virtual class bubble.
- **Lessons shared between Windows and Mac.** A `.foadpen` file saved on one opens on the other. Lessons saved by an older Windows version must be saved again with 2.6.0 before opening them on a Mac.
- **One notice at a time.** The update notice waits until the "what's new" note is closed.
- **Foad Pen pour Mac.** La même application existe maintenant sur Mac (macOS 13 ou plus récent, Intel et Apple Silicon) : stylo, surligneur, laser, gomme, lasso, formes, texte, formules, schémas, tableau de 16 pages, captures, cours et bulle de la classe virtuelle.
- **Des cours communs à Windows et au Mac.** Un fichier `.foadpen` enregistré sur l'un s'ouvre sur l'autre. Un cours enregistré par une ancienne version Windows doit être réenregistré avec la 2.6.0 avant d'être ouvert sur Mac.
- **Une seule annonce à la fois.** L'annonce de mise à jour attend que la note des nouveautés soit fermée.

## 2.5.1 (2026-12-25)

- **Updates come to you.** When a new version is out, a notice appears at the bottom right of the screen with an "Update now" button; no need to open Help any more. Foad Pen checks every 15 minutes instead of every 2 hours, and the notice also appears when Foad Pen is closed. It waits for the end of a virtual class or a PowerPoint slideshow.
- **Les mises à jour viennent à vous.** Quand une nouvelle version sort, une annonce apparaît en bas à droite de l'écran avec un bouton « Mettre à jour maintenant » ; plus besoin d'ouvrir l'aide. Foad Pen vérifie tous les quarts d'heure au lieu de toutes les 2 heures, et l'annonce apparaît aussi quand Foad Pen est fermé. Elle attend la fin d'une classe virtuelle ou d'un diaporama PowerPoint.

## 2.5.0 (2026-12-25)

- **Virtual class bubble.** When the teacher minimizes BigBlueButton, a small bubble at the top of the screen shows raised hands (with a button to lower them), who is speaking and new chat messages. It retracts by itself; tap it to see everything that happened since the start of the session, sorted by hands, speakers or messages. It runs as a separate process, so it works even when Foad Pen is closed, and stays hidden from students during screen sharing on recent Windows versions. It needs the BigBlueButton plugin in `bigbluebutton/`; data goes from the browser to the app inside the PC only.
- **What's new.** After an update, Foad Pen shows once a short note about the new feature.
- **Bulle de la classe virtuelle.** Quand l'enseignant réduit BigBlueButton, une petite bulle en haut de l'écran montre les mains levées (avec un bouton pour les baisser), qui parle et les nouveaux messages. Elle se rétracte toute seule ; un toucher ouvre tout ce qui s'est passé depuis le début de la séance, trié par mains, paroles ou messages. C'est un programme à part : elle marche même si Foad Pen est fermé, et les étudiants ne la voient pas pendant un partage d'écran sur les Windows récents. Elle a besoin du plugin BigBlueButton du dossier `bigbluebutton/` ; les données passent du navigateur à l'application sans sortir du PC.
- **Nouveautés.** Après une mise à jour, Foad Pen affiche une seule fois une courte annonce.

## 2.4.0 (2026-12-20)

- **Visual formula editor.** Formulas are built in boxes: tap Fraction and type directly in the numerator and denominator, with no braces or syntax. Power, index, root, n-th root, brackets, absolute value, mean, vector; limit with an editable "x → …" box, sums, products, integrals (single, double, contour) with editable bounds, derivatives d/dx and ∂/∂x; ln, log, exp, sin, cos, tan, max, min. Palette in tabs: digits 0–9 and operations, logic and sets, the Greek alphabet. Tap to place at the cursor, or drag into a box. The LaTeX text mode is kept, and existing formulas stay editable unchanged.
- **Formula window on small screens.** The window never exceeds the screen height; the content scrolls and the Close / Insert buttons always stay visible (tested need: 1024×576).
- **SVG import.** `<use>` and `<defs>` (including symbols), CSS styles, linear and radial gradients, patterns (hatching), clip paths, arrowheads (markers), multi-line text, nested `<svg>`, `<switch>` (draw.io files), images embedded in the file, blur and drop shadow. References to other files or to the web are never loaded. Anything that cannot be shown is reported by a "Schéma incomplet" badge on the drawing, instead of disappearing silently.
- **Self-test.** The built-in check no longer touches the current session and writes its report under a unique name.
- **Éditeur visuel de formules.** Les formules se construisent en cases : touchez Fraction et tapez directement au numérateur et au dénominateur, sans accolades ni syntaxe. Puissance, indice, racine, racine n-ième, parenthèses, valeur absolue, moyenne, vecteur ; limite avec une case « x → … » modifiable, sommes, produits, intégrales (simple, double, fermée) aux bornes modifiables, dérivées d/dx et ∂/∂x ; ln, log, exp, sin, cos, tan, max, min. Palette en onglets : chiffres 0 à 9 et opérations, logique et ensembles, alphabet grec. Toucher pour poser au curseur, ou glisser dans une case. Le mode texte LaTeX reste disponible, et les formules existantes restent modifiables sans changement.
- **Fenêtre des formules sur petit écran.** La fenêtre ne dépasse plus la hauteur de l'écran ; le contenu défile et les boutons Fermer / Insérer restent toujours visibles (besoin constaté en 1024×576).
- **Import SVG.** `<use>` et `<defs>` (dont les symboles), styles CSS, dégradés linéaires et radiaux, motifs (hachures), découpes, pointes de flèche, texte sur plusieurs lignes, `<svg>` imbriqués, `<switch>` (fichiers draw.io), images intégrées au fichier, flou et ombre portée. Les références vers d'autres fichiers ou vers le web ne sont jamais chargées. Ce qui ne peut pas être affiché est signalé par une pastille « Schéma incomplet » sur le dessin, au lieu de disparaître sans prévenir.
- **Vérification intégrée.** Elle ne touche plus à la séance en cours et enregistre son rapport sous un nom unique.

## 2.3.9 (2026-12-12)

- Foad Pen is now free software under the MIT License. New "Source code" button in Help › About. Bilingual contributing guide and issue templates.
- Foad Pen devient un logiciel libre sous licence MIT. Nouveau bouton « Code source » dans Aide › À propos. Guide de contribution et modèles d'issues bilingues.

## 2.3.8 (2026-11-30)

- Fixed: the left head of the double arrow was malformed; both heads are now identical.
- New stable download link that always serves the latest installer.
- Corrigé : la pointe gauche de la double flèche était déformée ; les deux pointes sont maintenant identiques.
- Lien de téléchargement fixe qui donne toujours le dernier installateur.

## 2.3.7 (2026-11-29)

- The pen starts in black. The "Check that everything works" button in Help is no longer cut off, and its report opens in front of the Help window.
- Le stylo démarre en noir. Le bouton « Vérifier le fonctionnement » de l'Aide n'est plus coupé, et son rapport s'ouvre devant la fenêtre d'Aide.

## 2.3.6 (2026-11-29)

- Placed formulas and text are editable: select them and tap "Edit the formula", or double-tap. The new version replaces the old one in place, at the same size; Ctrl+Z restores it.
- Les formules et textes posés sont modifiables : sélectionnez-les puis « Modifier la formule », ou touchez-les deux fois. La nouvelle version remplace l'ancienne au même endroit et à la même taille ; Ctrl+Z la rétablit.

## 2.3.5 (2026-11-29)

- Visible cursor in the pen colour and size, for the pen, highlighter and laser.
- Lasso selection: close the loop without lifting your finger and the content follows immediately; a single tap selects an element or a stroke.
- Curseur visible à la couleur et à la taille du stylo, du surligneur et du laser.
- Sélection au lasso : en refermant la boucle sans lever le doigt, le contenu suit aussitôt ; un simple toucher choisit un élément ou un trait.

## 2.3.4 (2026-11-29)

- Updates are served from a separate public repository, with SHA-256 verification.
- Les mises à jour sont servies par un dépôt public séparé, avec vérification SHA-256.

## 2.3.3 (2026-11-29)

- The collapsed toolbar tab can be moved. New versions are announced in the toolbar and installed in one tap, without uninstalling.
- L'onglet de la barre rétractée est déplaçable. Les nouvelles versions sont annoncées dans la barre et s'installent en un toucher, sans désinstallation.

## 2.3.2 (2026-11-29)

- The installer only copies a prebuilt program: the app is compiled by GitHub Actions on Windows, so nothing is compiled on teachers' machines and antivirus software no longer flags it. Application icon fixed in the installer and on the desktop.
- L'installateur copie un programme déjà compilé : l'application est compilée par GitHub Actions sous Windows, rien n'est compilé sur les postes et les antivirus ne la signalent plus. Icône de l'application corrigée dans l'installateur et sur le Bureau.

## 2.3.1 (2026-11-29)

- First public version: on-screen annotation, 16-page whiteboard, formulas and teaching diagrams, toolbar that retracts after 12 seconds with a lock, per-user installer.
- Première version publique : annotation à l'écran, tableau de 16 pages, formules et schémas pédagogiques, barre d'outils qui se rétracte après 12 secondes avec cadenas, installateur par utilisateur.
