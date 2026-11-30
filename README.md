<p align="center">
  <img src="assets/logo.png" width="140" alt="Logo Foad Pen, macaron de l'UJLoG">
</p>

<h1 align="center">Foad Pen</h1>

<p align="center">
  Annotation à l'écran et tableau numérique pour les cours en ligne<br>
  de la FOAD de l'Université Jean Lorougnon Guédé (UJLoG)
</p>

---

Foad Pen permet aux enseignants d'écrire par-dessus n'importe quel support de cours (PowerPoint, PDF, navigateur, Zoom, Meet, Teams) ou sur un tableau blanc de 16 pages, au doigt, au stylet ou à la souris. Il est pensé pour les ordinateurs tactiles de la FOAD et pour les cours de géosciences et d'hydrologie.

## Installer

Téléchargez le programme d'installation **FoadPen_Setup_x.y.z.exe** avec ce lien, qui donne toujours la dernière version : https://github.com/Armandodino/foad-pen-mises-a-jour/raw/main/FoadPen_Setup.exe , puis lancez-le. L'assistant installe Foad Pen pour l'utilisateur courant, sans droits administrateur, avec raccourcis Bureau et menu Démarrer et lancement automatique au démarrage de l'ordinateur.

Windows 10 ou 11 suffit : le .NET Framework 4 nécessaire est déjà présent.

## Fonctions

| | |
|---|---|
| **Écriture** | stylo sensible à la pression, surligneur, laser qui s'efface, gomme, sélection pour déplacer et agrandir |
| **Formes** | ligne, flèche, double flèche, pointillés, rectangle, ellipse, triangle, repère gradué |
| **Texte** | saisie au clavier physique ou tactile, modification d'un texte déjà posé |
| **Mathématiques** | symboles, 55 formules prêtes (hydrologie, hydrogéologie, géosciences, statistiques), éditeur de type LaTeX avec aperçu |
| **Schémas** | 13 schémas pédagogiques (bassin versant, cycle de l'eau, hydrogramme, aquifères, Strahler, Thiessen, hypsométrie, coupe géologique…) et schémas personnels |
| **Tableau** | 16 pages, 7 fonds (blanc, quadrillé, ligné, millimétré, pointillé, ardoise, noir), navigation intégrée au bas du tableau |
| **Présentation** | halo autour du curseur, projecteur, masquage des annotations |
| **Cours** | capture d'écran, enregistrement et réouverture d'un cours complet, export des pages en images |
| **Barre d'outils** | placée à droite, se rétracte toute seule après 12 secondes, cadenas pour la garder ouverte |

## Mises à jour

Chaque poste consulte le manifeste public `https://raw.githubusercontent.com/Armandodino/foad-pen-mises-a-jour/main/version.txt`. Ce dépôt de mises à jour reste public ; le dépôt du code source peut donc être privé. Quand une version plus récente y est publiée, la barre d'outils affiche un bandeau « Mise à jour disponible » : un toucher télécharge le nouvel installateur, vérifie son empreinte SHA-256 et l'installe par-dessus l'ancienne version, sans désinstaller et sans perdre les cours ni les réglages.

Pour publier une nouvelle version :

1. changer le numéro de version dans `src/App.cs` (`Info.Version`, `AssemblyVersion`, `AssemblyFileVersion`) ;
2. décrire les nouveautés dans `setup/notes.txt` ;
3. pousser sur `main`.

GitHub Actions ([`.github/workflows/build.yml`](.github/workflows/build.yml)) compile alors `FoadPen.exe` sur un serveur Windows avec le compilateur du .NET Framework, construit l'installateur avec NSIS, et publie l'installateur et le manifeste `version.txt` (version, adresse, empreinte SHA-256, notes) dans le dépôt public `foad-pen-mises-a-jour`, grâce au secret `MAJ_TOKEN` (jeton GitHub à accès limité à ce seul dépôt). Une copie reste dans `publication/`.

## Organisation du dépôt

```
src/          code de l'application (C# 5 / WPF, .NET Framework 4)
assets/       logo, icône, schémas SVG intégrés
setup/        script de l'installateur (NSIS), visuels, conditions d'utilisation
publication/  installateur courant et manifeste de mise à jour
dev/          scripts : génération des schémas, des icônes et du fichier .ico
.github/      construction automatique sur Windows (GitHub Actions)
compiler.bat  compilation rapide sous Windows avec le compilateur fourni par Windows
```

L'installateur, construit avec [NSIS 3](https://nsis.sourceforge.io), copie simplement le programme déjà compilé : aucune compilation n'a lieu sur les postes.

## Auteur et droits

Conception et développement : **Armando ANZAN**.

© 2026 FOAD, Université Jean Lorougnon Guédé (UJLoG), Daloa, Côte d'Ivoire. Tous droits réservés. Voir les [conditions d'utilisation](setup/Conditions.txt).
