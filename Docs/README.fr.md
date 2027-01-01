<div align="center">

[English](../README.md) · **Français** · [Español](README.es.md) · [Deutsch](README.de.md) · [Português (Brasil)](README.pt.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-CN.md)

<img src="ico.png" alt="Logo Skrib" width="220" />

# Skrib

Un éditeur de texte Windows léger pour des notes rapides et une édition simple.

Développé avec WinUI 3 pour Windows 10 et Windows 11.

[Obtenir sur le Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ Fonctionnalités

- Édition en texte brut pour `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, le code source et plus encore
- Aperçu Markdown rendu
- Rechercher et remplacer avec compteur de résultats
- Menu des fichiers récents
- Zoom du texte de l'éditeur (Ctrl + molette de la souris, ou menu Affichage)
- Retour à la ligne et transparence de l'éditeur en option
- Thèmes clair, sombre et système
- Arrière-plans de fenêtre Mica et Acrylic
- Langues de l'interface : français, anglais, espagnol, allemand, portugais du Brésil, japonais, coréen et chinois simplifié
- Lien pour noter l'application sur le Microsoft Store

## 📸 Aperçu

| Clair | Sombre |
| --- | --- |
| ![Skrib en thème clair](screenshots/fr/screenshot-light-fr.png) | ![Skrib en thème sombre](screenshots/fr/screenshot-dark-fr.png) |

| Paramètres | Langue | Aperçu Markdown |
| --- | --- | --- |
| ![Paramètres](screenshots/fr/screenshot-settings-fr.png) | ![Sélecteur de langue](screenshots/fr/screenshot-languages-fr.png) | ![Aperçu Markdown](screenshots/fr/screenshot-preview-fr.png) |

## 📦 Installation

Skrib est disponible uniquement sur le [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k). Les mises à jour sont distribuées automatiquement par le Store.

> Les versions GitHub ne fournissent pas d'installateur.

## 🛠️ Prérequis

Pour compiler et lancer Skrib depuis les sources :

- Windows 10 version 1809 (build 17763) ou plus récent, ou Windows 11
- [SDK .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 ou plus récent avec la charge de travail **Développement .NET Desktop** (recommandé), ou tout éditeur avec le SDK .NET
- [Git](https://git-scm.com/downloads)
- Le **mode Développeur** Windows activé (Paramètres > Système > Pour les développeurs), requis pour déployer le paquet MSIX en débogage
- Windows App SDK 1.8 (restauré automatiquement depuis NuGet)

Framework cible : `net8.0-windows10.0.19041.0`

## 🚀 Prise en main

Cloner le dépôt :

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

Compiler l'application. Une plateforme doit être indiquée, car `AnyCPU` n'est pas pris en charge pour le paquet :

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Plateformes prises en charge : `x64`, `x86`, `arm64` (voir `RuntimeIdentifiers` dans `Skrib/Skrib.csproj`).

Créer une compilation Release :

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

Lancer les tests unitaires :

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

Pour déboguer avec l'interface, Hot Reload et le concepteur, ouvrir `Skrib/Skrib.csproj` dans Visual Studio 2022 et appuyer sur `F5`.

## 🗂️ Organisation du projet

| Chemin | Description |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | Éditeur, menus, page des paramètres et barre d'état |
| `Skrib/App.xaml(.cs)` | Démarrage, instance unique et ouverture de fichiers |
| `Skrib/ResizeHelper.cs` et autres aides | Lissage du redimensionnement, recherche, fichiers récents, rendu Markdown, traductions |
| `Skrib/Package.appxmanifest` | Identité, associations de fichiers et métadonnées du Store |
| `Skrib/Assets` | Icônes, tuiles et drapeaux intégrés au paquet |

## 🔢 Version

La version doit rester identique dans trois endroits :

- `Version` et `PackageVersion` dans `Skrib/Skrib.csproj`
- `Version` dans `Skrib/Package.appxmanifest`

Version actuelle : **1.0.6.0**

## 🔏 Empaquetage et signature locaux

- Les paquets de test locaux sont signés avec le certificat de développement `Skrib/Skrib_TemporaryKey.pfx`. Ce fichier est ignoré par Git et exporté sans mot de passe.
- Son sujet doit correspondre au `Publisher` dans `Package.appxmanifest`.
- Faire confiance au `.cer` généré à côté du paquet (`AppPackages/*_Test/`) avant de l'installer.
- Sans le `.pfx`, le projet se compile quand même, mais le paquet n'est pas signé.
- Les envois au Store sont signés par Microsoft après publication.

## 🤝 Contribuer

Envie d'aider ? Lisez [Contributing](../CONTRIBUTING.md) pour les règles, les étapes d'installation et la marche à suivre pour proposer une modification.
