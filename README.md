<p align="center">
  <img src="assets/logo.png" width="140" alt="Foad Pen logo, UJLoG emblem">
</p>

<h1 align="center">Foad Pen</h1>

<p align="center">
  <b>On-screen annotation and digital whiteboard for online teaching</b><br>
  <b>Annotation à l'écran et tableau numérique pour l'enseignement en ligne</b>
</p>

<p align="center">
  <a href="#english">English</a> · <a href="#français">Français</a> ·
  <a href="https://github.com/Armandodino/foad-pen-mises-a-jour/raw/main/FoadPen_Setup.exe"><b>Windows</b></a> ·
  <a href="https://github.com/Armandodino/foad-pen/releases/download/mac/FoadPen_Mac.dmg"><b>Mac</b></a>
</p>

<p align="center">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt="macOS 13+" src="https://img.shields.io/badge/macOS-13%2B-555555">
  <img alt=".NET Framework 4" src="https://img.shields.io/badge/.NET%20Framework-4.x-512BD4">
  <img alt="C# / WPF" src="https://img.shields.io/badge/C%23-WPF-239120">
  <img alt="No dependencies" src="https://img.shields.io/badge/dependencies-none-success">
  <img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-blue">
  <img alt="Build" src="https://github.com/Armandodino/foad-pen/actions/workflows/build.yml/badge.svg">
</p>

---

## English

### Why Foad Pen

The distance learning department (FOAD) of Université Jean Lorougnon Guédé (UJLoG) in Daloa, Côte d'Ivoire, teaches online on touch-screen PCs. Teachers needed a way to write over any course material (PowerPoint, PDF, a browser, Zoom, Meet or Teams) and to switch to a whiteboard, with tools fitted to their subjects: mathematics, geosciences and hydrology.

Commercial tools such as Epic Pen cover the annotation part, but not the subject content; their full feature set is paid and they cannot be adapted. Foad Pen is a free and open-source alternative built for these classrooms. It is used today on the FOAD machines, and any school or university can use and adapt it.

### Screenshots

<img src="docs/captures/annotation-bureau.jpg" alt="Writing directly on the Windows desktop, over any application">

Writing directly on the Windows desktop, over any application

| | |
|---|---|
| <img src="docs/captures/tableau-cycle-de-l-eau.jpg" alt="Whiteboard: a teaching diagram annotated during a lesson"><br>Whiteboard: a teaching diagram annotated during a lesson | <img src="docs/captures/mathematiques.jpg" alt="Ready-made formulas on the slate background"><br>Ready-made formulas on the slate background |
| <img src="docs/captures/editeur-de-formule.jpg" alt="Visual formula editor with live preview"><br>Visual formula editor with live preview | <img src="docs/captures/schemas.jpg" alt="Library of teaching diagrams"><br>Library of teaching diagrams |

<img src="docs/captures/projecteur.jpg" alt="Spotlight: the screen darkens except around the cursor">

Spotlight: the screen darkens except around the cursor

### The class bubble

When a teacher shares a document or minimizes the online class, the students disappear from view: raised hands and questions go unnoticed. Foad Pen keeps them in sight with a small bubble at the top of the screen.

<img src="docs/captures/bulle-reactions.jpg" alt="Class bubble on the Windows desktop: two raised hands, the current speaker and a new message">

Raised hands, the current speaker and a new message, while the class is minimized

| | |
|---|---|
| <img src="docs/captures/bulle-mains-et-messages.jpg" alt="Several raised hands in order of arrival, and the latest messages"><br>Several raised hands, in order, and the latest messages | <img src="docs/captures/bulle-historique.jpg" alt="Session history, sorted by hands, speakers and messages"><br>One click opens the session history |

- **Raised hands**, in order, each with a button to lower it without going back to the class.
- **Who is speaking**, by name.
- **New messages** from the public chat.
- **History** since the start of the session, sorted by hands, speakers and messages.
- **Discreet.** The bubble retracts by itself, and on recent versions of Windows students do not see it when the teacher shares the screen.
- **Private.** The data goes from the browser to Foad Pen inside the computer, without passing through another server.

It works with BigBlueButton 3.0 and the plugin in [`bigbluebutton/`](bigbluebutton/), on Windows and Mac, even when the Foad Pen toolbar is closed. The names shown here are fictitious.

### Features

| | |
|---|---|
| **Writing** | pressure-sensitive pen, highlighter, fading laser pointer, eraser, lasso selection (close the loop and the content follows your finger) |
| **Shapes** | line, arrow, double arrow, dashed line, rectangle, ellipse, triangle, graduated axes |
| **Text** | typed with a physical or on-screen keyboard; placed text stays editable |
| **Mathematics** | symbol palette, 55 ready-made formulas (hydrology, hydrogeology, geosciences, statistics), LaTeX-like editor with live preview; placed formulas stay editable |
| **Diagrams** | 13 teaching diagrams (watershed, water cycle, flood hydrograph, aquifers, Strahler order, Thiessen polygons, hypsometric curve, geological cross-section…) plus the teacher's own |
| **Whiteboard** | 16 pages, 7 backgrounds (white, grid, lined, graph paper, dotted, slate, black), page navigation built into the bottom of the board |
| **Presenting** | cursor halo, spotlight, hide or show annotations |
| **Course files** | screen capture to a Desktop folder, save and reopen a whole lesson, export pages as images |
| **Virtual class bubble** | when BigBlueButton is minimized, a small retractable bubble shows raised hands (with a button to lower them), who is speaking and chat messages, with the history of the session; it is a separate process that works even when Foad Pen is closed |
| **Toolbar** | docked on the right at startup, retracts after 12 seconds of inactivity, lock to keep it open, movable tab when collapsed |
| **Updates** | a notice at the bottom right of the screen announces new versions, even when Foad Pen is closed, and installs them in one tap, with SHA-256 verification |

### Install

Both links always point to the latest version.

| Computer | Download | What it contains |
|---|---|---|
| **Windows 10, 11** | [FoadPen_Setup.exe](https://github.com/Armandodino/foad-pen-mises-a-jour/raw/main/FoadPen_Setup.exe) | Foad Pen and the virtual class bubble |
| **Mac** (macOS 13+) | [FoadPen_Mac.dmg](https://github.com/Armandodino/foad-pen/releases/download/mac/FoadPen_Mac.dmg) | The same application: pen, whiteboard and virtual class bubble |

On a Mac, the app is not signed with Apple: on first launch, go to System Settings > Privacy & Security and click "Open Anyway". Teach with Chrome; Safari blocks the link with the bubble.

On Windows, run the installer. It installs for the current user, with no administrator rights, and adds Desktop and Start menu shortcuts and an optional launch at startup. Windows 10 or 11 is enough: the required .NET Framework 4 ships with Windows.

### Technical highlights

- **Zero dependencies.** About 11,000 lines of C# 5 and WPF, compiled with the C# compiler that ships with every Windows installation. No NuGet packages, no runtime to install.
- **Own math renderer.** A LaTeX subset (fractions, roots, indices and exponents, sums, integrals, products, limits, stretchy brackets, Greek letters, accents) is laid out with a box model and drawn as vector geometry.
- **Own SVG renderer.** The diagram library is stored as SVG and rendered natively, so diagrams stay sharp at any size and can be recoloured.
- **Transparent overlay.** A topmost layered window switches between drawing mode and click-through mode (`WS_EX_TRANSPARENT`), with global hotkeys and GDI screen capture.
- **Per-page undo history**, session saving in a compact text format, and a built-in self-test that checks every tool and writes a report.
- **Safe in-place updates.** A public manifest gives the version, the installer URL and its SHA-256 hash. The app downloads the installer, verifies the hash, then runs it silently and restarts. Teachers never uninstall or reinstall.
- **Reproducible releases.** GitHub Actions compiles the app on Windows, builds the NSIS installer and publishes it. The installer only copies a prebuilt binary; nothing is compiled on the teachers' machines, which also keeps antivirus software quiet.

- **Native Mac version.** Written in Swift, it reuses the same icons, formulas, symbols and diagrams, taken from the Windows sources at build time. Formulas are drawn by MathJax and typed with MathLive. Course files (`.foadpen`) open on both systems.

### Build from source

On Windows, with no extra tooling:

```bat
compiler.bat
```

This calls `csc.exe` from `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` and produces `FoadPen.exe`. Run `FoadPen.exe /test` to launch the self-test.

To build the installer, install [NSIS 3](https://nsis.sourceforge.io) and run:

```bat
makensis /INPUTCHARSET UTF8 /DVERSION=2.6.0 setup\FoadPen.nsi
```

### Releasing a version

1. Bump the version in `src/App.cs` (`Info.Version`, `AssemblyVersion`, `AssemblyFileVersion`).
2. Describe the changes in [`CHANGELOG.md`](CHANGELOG.md) (English and French) and, for the in-app notice, in `setup/notes.txt`.
3. Push to `main`.

The [workflow](.github/workflows/build.yml) compiles, packages, creates the GitHub [Release](https://github.com/Armandodino/foad-pen/releases) with the installer attached, and publishes the installer and `version.txt` to the public repository [foad-pen-mises-a-jour](https://github.com/Armandodino/foad-pen-mises-a-jour). It uses the `MAJ_TOKEN` secret, a fine-grained token limited to that one repository. Every installed copy picks up the new version within two hours.

### Repository layout

```
src/          application source (C# 5 / WPF, .NET Framework 4)
assets/       logo, icon, built-in SVG diagrams
setup/        NSIS installer script, wizard artwork, license page, release notes
publication/  current installer and update manifest
dev/          scripts that generate the diagrams, icons and .ico file
bigbluebutton/  BigBlueButton 3.0 plugin that feeds the virtual class bubble
mac/            Foad Pen for Mac (Swift: AppKit and SwiftUI)
.github/      automated Windows build and release (GitHub Actions)
compiler.bat  one-step build on Windows
```

### Contributing

Contributions are welcome: new teaching diagrams, formulas for other subjects, translations, bug reports and fixes. See [CONTRIBUTING.md](CONTRIBUTING.md).

### Author and license

Designed, developed and maintained by **Armando ANZAN** for the FOAD of Université Jean Lorougnon Guédé.

Foad Pen is free software released under the [MIT License](LICENSE). The UJLoG emblem and name belong to the university and are not covered by this license: a modified version distributed outside UJLoG must use its own logo.

---

## Français

### Pourquoi Foad Pen

La Formation Ouverte et À Distance (FOAD) de l'Université Jean Lorougnon Guédé (UJLoG) de Daloa, en Côte d'Ivoire, donne ses cours en ligne sur des ordinateurs tactiles. Les enseignants avaient besoin d'écrire par-dessus n'importe quel support (PowerPoint, PDF, navigateur, Zoom, Meet ou Teams) et de passer sur un tableau blanc, avec des outils adaptés à leurs matières : mathématiques, géosciences et hydrologie.

Les outils commerciaux comme Epic Pen couvrent l'annotation, mais pas le contenu disciplinaire ; leur version complète est payante et ils ne peuvent pas être adaptés. Foad Pen est une alternative libre et gratuite, conçue pour ces salles. Il est utilisé aujourd'hui sur les postes de la FOAD, et toute école ou université peut l'utiliser et l'adapter.

### Captures d'écran

<img src="docs/captures/annotation-bureau.jpg" alt="Écrire directement sur le bureau Windows, par-dessus n'importe quelle application">

Écrire directement sur le bureau Windows, par-dessus n'importe quelle application

| | |
|---|---|
| <img src="docs/captures/tableau-cycle-de-l-eau.jpg" alt="Tableau : un schéma pédagogique annoté pendant le cours"><br>Tableau : un schéma pédagogique annoté pendant le cours | <img src="docs/captures/mathematiques.jpg" alt="Formules prêtes à poser, sur fond ardoise"><br>Formules prêtes à poser, sur fond ardoise |
| <img src="docs/captures/editeur-de-formule.jpg" alt="Éditeur visuel de formule avec aperçu en direct"><br>Éditeur visuel de formule avec aperçu en direct | <img src="docs/captures/schemas.jpg" alt="Bibliothèque de schémas pédagogiques"><br>Bibliothèque de schémas pédagogiques |

<img src="docs/captures/projecteur.jpg" alt="Projecteur : l'écran s'assombrit sauf autour du curseur">

Projecteur : l'écran s'assombrit sauf autour du curseur

### La bulle de réaction

Quand l'enseignant projette un document ou réduit la classe en ligne, il ne voit plus ses étudiants : les mains levées et les questions passent inaperçues. Foad Pen les garde sous ses yeux, dans une petite bulle en haut de l'écran.

<img src="docs/captures/bulle-reactions.jpg" alt="Bulle de réaction sur le bureau Windows : deux mains levées, la personne qui parle et un nouveau message">

Les mains levées, la personne qui parle et un nouveau message, pendant que la classe est réduite

| | |
|---|---|
| <img src="docs/captures/bulle-mains-et-messages.jpg" alt="Plusieurs mains levées, dans l'ordre, et les derniers messages"><br>Plusieurs mains levées, dans l'ordre, et les derniers messages | <img src="docs/captures/bulle-historique.jpg" alt="Historique de la séance, trié par mains, paroles et messages"><br>Un clic ouvre l'historique de la séance |

- **Les mains levées**, dans l'ordre, avec un bouton pour les baisser sans revenir dans la classe.
- **La personne qui parle**, avec son nom.
- **Les nouveaux messages** de la discussion publique.
- **L'historique** depuis le début de la séance, trié par mains, paroles et messages.
- **Discrète.** La bulle se rétracte toute seule et, sur les versions récentes de Windows, les étudiants ne la voient pas quand l'enseignant partage son écran.
- **Confidentielle.** Les données passent du navigateur à Foad Pen à l'intérieur de l'ordinateur, sans passer par un autre serveur.

Elle fonctionne avec BigBlueButton 3.0 et le plugin du dossier [`bigbluebutton/`](bigbluebutton/), sur Windows et sur Mac, même quand la barre de Foad Pen est fermée. Les noms affichés ici sont fictifs.

### Fonctions

| | |
|---|---|
| **Écriture** | stylo sensible à la pression, surligneur, laser qui s'efface, gomme, sélection au lasso (on referme la boucle et le contenu suit le doigt) |
| **Formes** | ligne, flèche, double flèche, pointillés, rectangle, ellipse, triangle, repère gradué |
| **Texte** | saisie au clavier physique ou tactile ; un texte posé reste modifiable |
| **Mathématiques** | palette de symboles, 55 formules prêtes (hydrologie, hydrogéologie, géosciences, statistiques), éditeur de type LaTeX avec aperçu ; une formule posée reste modifiable |
| **Schémas** | 13 schémas pédagogiques (bassin versant, cycle de l'eau, hydrogramme de crue, aquifères, ordre de Strahler, polygones de Thiessen, courbe hypsométrique, coupe géologique…) et schémas personnels |
| **Tableau** | 16 pages, 7 fonds (blanc, quadrillé, ligné, millimétré, pointillé, ardoise, noir), navigation intégrée au bas du tableau |
| **Présentation** | halo autour du curseur, projecteur, masquage des annotations |
| **Cours** | capture d'écran dans un dossier du Bureau, enregistrement et réouverture d'un cours complet, export des pages en images |
| **Bulle de la classe virtuelle** | quand BigBlueButton est réduit, une petite bulle rétractable montre les mains levées (avec un bouton pour les baisser), qui parle et les messages, avec l'historique de la séance ; c'est un programme à part, qui marche même si Foad Pen est fermé |
| **Barre d'outils** | placée à droite au démarrage, se rétracte après 12 secondes sans usage, cadenas pour la garder ouverte, onglet déplaçable une fois rétractée |
| **Mises à jour** | l'application annonce les nouvelles versions et les installe en un toucher, avec vérification SHA-256 |

### Installer

Ces deux liens donnent toujours la dernière version.

| Ordinateur | Téléchargement | Contenu |
|---|---|---|
| **Windows 10, 11** | [FoadPen_Setup.exe](https://github.com/Armandodino/foad-pen-mises-a-jour/raw/main/FoadPen_Setup.exe) | Foad Pen et la bulle de la classe virtuelle |
| **Mac** (macOS 13 ou plus récent) | [FoadPen_Mac.dmg](https://github.com/Armandodino/foad-pen/releases/download/mac/FoadPen_Mac.dmg) | La même application : stylo, tableau et bulle de la classe virtuelle |

Sur Mac, l'application n'est pas signée auprès d'Apple : à la première ouverture, allez dans Réglages Système > Confidentialité et sécurité, puis cliquez sur « Ouvrir quand même ». Faites vos classes avec Chrome ; Safari bloque la liaison avec la bulle.

Sous Windows, lancez l'installateur. Il installe Foad Pen pour l'utilisateur courant, sans droits administrateur, avec raccourcis Bureau et menu Démarrer et lancement facultatif au démarrage. Windows 10 ou 11 suffit : le .NET Framework 4 nécessaire est fourni avec Windows.

### Points techniques

- **Aucune dépendance.** Environ 11 000 lignes de C# 5 et WPF, compilées avec le compilateur C# présent dans toute installation de Windows. Aucun paquet NuGet, aucun environnement à installer.
- **Moteur de formules maison.** Un sous-ensemble de LaTeX (fractions, racines, indices et exposants, sommes, intégrales, produits, limites, parenthèses extensibles, lettres grecques, accents) est mis en page selon un modèle de boîtes et dessiné en vectoriel.
- **Moteur SVG maison.** Les schémas sont stockés en SVG et rendus nativement : ils restent nets à toute taille et changent de couleur.
- **Calque transparent.** Une fenêtre au premier plan bascule entre mode dessin et mode souris qui laisse passer les clics (`WS_EX_TRANSPARENT`), avec raccourcis clavier globaux et capture d'écran GDI.
- **Historique d'annulation par page**, enregistrement des cours dans un format texte compact, et vérification intégrée qui teste chaque outil et produit un rapport.
- **Mises à jour sûres, sur place.** Un manifeste public donne la version, l'adresse de l'installateur et son empreinte SHA-256. L'application télécharge l'installateur, vérifie l'empreinte, l'exécute en silence et redémarre. Les enseignants ne désinstallent ni ne réinstallent jamais.
- **Publications reproductibles.** GitHub Actions compile l'application sous Windows, construit l'installateur NSIS et le publie. L'installateur se contente de copier le programme déjà compilé : rien n'est compilé sur les postes, ce qui évite aussi les alertes des antivirus.

- **Version Mac native.** Écrite en Swift, elle reprend les mêmes icônes, formules, symboles et schémas, tirés des sources Windows à la construction. Les formules sont dessinées par MathJax et saisies avec MathLive. Les cours (`.foadpen`) s'ouvrent sur les deux systèmes.

### Compiler depuis les sources

Sous Windows, sans aucun outil supplémentaire :

```bat
compiler.bat
```

Le script appelle `csc.exe` dans `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` et produit `FoadPen.exe`. `FoadPen.exe /test` lance la vérification intégrée.

Pour construire l'installateur, installez [NSIS 3](https://nsis.sourceforge.io) puis lancez :

```bat
makensis /INPUTCHARSET UTF8 /DVERSION=2.6.0 setup\FoadPen.nsi
```

### Publier une version

1. Changer le numéro de version dans `src/App.cs` (`Info.Version`, `AssemblyVersion`, `AssemblyFileVersion`).
2. Décrire les nouveautés dans [`CHANGELOG.md`](CHANGELOG.md) (anglais et français) et, pour l'annonce dans l'application, dans `setup/notes.txt`.
3. Pousser sur `main`.

Le [workflow](.github/workflows/build.yml) compile, empaquette, crée la [Release](https://github.com/Armandodino/foad-pen/releases) GitHub avec l'installateur en pièce jointe, et publie l'installateur et `version.txt` dans le dépôt public [foad-pen-mises-a-jour](https://github.com/Armandodino/foad-pen-mises-a-jour), grâce au secret `MAJ_TOKEN`, un jeton limité à ce seul dépôt. Chaque poste installé reçoit la nouvelle version dans les deux heures.

### Organisation du dépôt

```
src/          code de l'application (C# 5 / WPF, .NET Framework 4)
assets/       logo, icône, schémas SVG intégrés
setup/        script de l'installateur NSIS, visuels, page de licence, notes de version
publication/  installateur courant et manifeste de mise à jour
dev/          scripts de génération des schémas, des icônes et du fichier .ico
mac/          Foad Pen pour Mac (Swift : AppKit et SwiftUI)
.github/      construction, essais et publication automatiques (GitHub Actions)
compiler.bat  compilation en une étape sous Windows
```

### Contribuer

Les contributions sont les bienvenues : nouveaux schémas pédagogiques, formules pour d'autres disciplines, traductions, signalements et corrections de bugs. Voir [CONTRIBUTING.md](CONTRIBUTING.md).

### Auteur et licence

Conception, développement et maintenance : **Armando ANZAN**, pour la FOAD de l'Université Jean Lorougnon Guédé.

Foad Pen est un logiciel libre distribué sous [licence MIT](LICENSE). Le macaron et le nom de l'UJLoG appartiennent à l'université et ne sont pas couverts par cette licence : une version modifiée diffusée en dehors de l'UJLoG doit utiliser son propre logo.

---

<p align="center">
  © 2026 Armando ANZAN · MIT License / licence MIT<br>
  Built for the FOAD of Université Jean Lorougnon Guédé (UJLoG), Daloa, Côte d'Ivoire.
</p>
