<div align="center">

[English](../README.md) · [Français](README.fr.md) · [Español](README.es.md) · **Deutsch** · [Português (Brasil)](README.pt.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-CN.md)

<img src="ico.png" alt="Skrib-Logo" width="220" />

# Skrib

Ein schlanker Texteditor für Windows für schnelle Notizen und einfache Bearbeitung.

Entwickelt mit WinUI 3 für Windows 10 und Windows 11.

[Im Microsoft Store erhältlich](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ Funktionen

- Klartextbearbeitung für `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, Quellcode und mehr
- Gerenderte Markdown-Vorschau
- Suchen und Ersetzen mit Trefferzähler
- Menü für zuletzt verwendete Dateien
- Textzoom im Editor (Strg + Mausrad oder Menü Ansicht)
- Optionaler Zeilenumbruch und transparente Editorfläche
- Helle, dunkle und Systemthemen
- Mica- und Acryl-Hintergründe für das Fenster
- Oberflächensprachen: Französisch, Englisch, Spanisch, Deutsch, brasilianisches Portugiesisch, Japanisch, Koreanisch und vereinfachtes Chinesisch
- Link zum Bewerten im Microsoft Store

## 📸 Screenshots

| Hell | Dunkel |
| --- | --- |
| ![Skrib im hellen Thema](screenshots/de/screenshot-light-de.png) | ![Skrib im dunklen Thema](screenshots/de/screenshot-dark-de.png) |

| Einstellungen | Sprache | Markdown-Vorschau |
| --- | --- | --- |
| ![Einstellungen](screenshots/de/screenshot-settings-de.png) | ![Sprachauswahl](screenshots/de/screenshot-languages-de.png) | ![Markdown-Vorschau](screenshots/de/screenshot-preview-de.png) |

## 📦 Installation

Skrib ist ausschließlich im [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k) erhältlich. Aktualisierungen werden automatisch über den Store geliefert.

> GitHub-Releases bieten keine Installationsprogramme.

## 🛠️ Voraussetzungen

Um Skrib aus dem Quellcode zu erstellen und auszuführen:

- Windows 10 Version 1809 (Build 17763) oder neuer, oder Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 oder neuer mit der Workload **.NET Desktop Development** (empfohlen) oder ein beliebiger Editor mit dem .NET SDK
- [Git](https://git-scm.com/downloads)
- Windows **Entwicklermodus** aktiviert (Einstellungen > System > Für Entwickler), erforderlich zum Bereitstellen des MSIX-Pakets zum Debuggen
- Windows App SDK 1.8 (wird automatisch aus NuGet wiederhergestellt)

Zielframework: `net8.0-windows10.0.19041.0`

## 🚀 Erste Schritte

Repository klonen:

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

App erstellen. Eine Plattform muss angegeben werden, da `AnyCPU` für die Paketierung nicht unterstützt wird:

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Unterstützte Plattformen: `x64`, `x86`, `arm64` (siehe `RuntimeIdentifiers` in `Skrib/Skrib.csproj`).

Release-Build erstellen:

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

Unit-Tests ausführen:

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

Zum Debuggen mit Oberfläche, Hot Reload und Designer `Skrib/Skrib.csproj` in Visual Studio 2022 öffnen und `F5` drücken.

## 🗂️ Projektstruktur

| Pfad | Beschreibung |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | Editor, Menüs, Einstellungsseite und Statusleiste |
| `Skrib/App.xaml(.cs)` | Start, Einzelinstanz und Dateiaktivierung |
| `Skrib/ResizeHelper.cs` und weitere Hilfsklassen | Glättung der Größenänderung, Suche, zuletzt verwendete Dateien, Markdown-Darstellung, Übersetzungen |
| `Skrib/Package.appxmanifest` | Identität, Dateizuordnungen und Store-Metadaten |
| `Skrib/Assets` | Mit dem Paket gebündelte Symbole, Kacheln und Flaggen |

## 🔢 Versionierung

Die Version muss an drei Stellen gleich sein:

- `Version` und `PackageVersion` in `Skrib/Skrib.csproj`
- `Version` in `Skrib/Package.appxmanifest`

Aktuelle Version: **1.0.6.0**

## 🔏 Lokale Paketierung und Signierung

- Lokale Testpakete werden mit dem Entwicklungszertifikat `Skrib/Skrib_TemporaryKey.pfx` signiert. Diese Datei wird von Git ignoriert und ohne Passwort exportiert.
- Ihr Betreff muss mit dem `Publisher` in `Package.appxmanifest` übereinstimmen.
- Dem `.cer`-Zertifikat, das neben dem Paket erzeugt wird (`AppPackages/*_Test/`), muss vertraut werden, bevor das Paket installiert wird.
- Ohne die `.pfx`-Datei wird das Projekt weiterhin erstellt, aber das Paket ist nicht signiert.
- Store-Einreichungen werden nach der Veröffentlichung von Microsoft signiert.

## 🤝 Mitwirken

Du möchtest helfen? Lies [Contributing](../CONTRIBUTING.md) für die Richtlinien, die Einrichtungsschritte und die Vorgehensweise für Änderungsvorschläge.
