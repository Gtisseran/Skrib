<div align="center">

**English** · [Français](Docs/README.fr.md) · [Español](Docs/README.es.md) · [Deutsch](Docs/README.de.md) · [Português (Brasil)](Docs/README.pt.md) · [日本語](Docs/README.ja.md) · [한국어](Docs/README.ko.md) · [简体中文](Docs/README.zh-CN.md)

<img src="Docs/ico.png" alt="Skrib logo" width="220" />

# Skrib

A lightweight Windows text editor for quick notes and simple editing.

Built with WinUI 3 for Windows 10 and Windows 11.

[Get it on the Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ Features

- Plain-text editing for `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, source code and more
- Rendered Markdown preview
- Find and replace with match counter
- Recent files menu
- Editor text zoom (Ctrl + mouse wheel, or View menu)
- Optional word wrap and editor transparency
- Light, dark and system themes
- Mica and Acrylic window backgrounds
- Interface languages: French, English, Spanish, German, Brazilian Portuguese, Japanese, Korean, Simplified Chinese
- Microsoft Store rating link

## 📸 Screenshots

| Light | Dark |
| --- | --- |
| ![Skrib in light theme](Docs/screenshots/en/screenshot-light-en.png) | ![Skrib in dark theme](Docs/screenshots/en/screenshot-dark-en.png) |

| Settings | Language | Markdown preview |
| --- | --- | --- |
| ![Settings](Docs/screenshots/en/screenshot-settings-en.png) | ![Language picker](Docs/screenshots/en/screenshot-languages-en.png) | ![Markdown preview](Docs/screenshots/en/screenshot-preview-en.png) |

## 📦 Installation

Skrib is available exclusively from the [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k). Updates are delivered automatically through the Store.

> GitHub releases do not provide installers.

## 🛠️ Requirements

To build and run Skrib from source:

- Windows 10 version 1809 (build 17763) or later, or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 or later with the **.NET Desktop Development** workload (recommended), or any editor with the .NET SDK
- [Git](https://git-scm.com/downloads)
- Windows **Developer Mode** enabled (Settings > System > For developers), required to deploy the MSIX package for debugging
- Windows App SDK 1.8 (restored automatically from NuGet)

Target framework: `net8.0-windows10.0.19041.0`

## 🚀 Getting Started

Clone the repository:

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

Build the app. A platform must be specified, since `AnyCPU` is not supported for packaging:

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Supported platforms: `x64`, `x86`, `arm64` (see `RuntimeIdentifiers` in `Skrib/Skrib.csproj`).

Create a Release build:

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

Run the unit tests:

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

To debug with the UI, Hot Reload and the designer, open `Skrib/Skrib.csproj` in Visual Studio 2022 and press `F5`.

## 🗂️ Project Layout

| Path | Description |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | Editor, menus, settings page and status bar |
| `Skrib/App.xaml(.cs)` | Startup, single-instance handling and file activation |
| `Skrib/ResizeHelper.cs` and other helpers | Resize smoothing, search, recent files, Markdown rendering, translations |
| `Skrib/Package.appxmanifest` | Identity, file associations and Store metadata |
| `Skrib/Assets` | Icons, tiles and flags bundled with the package |

## 🔢 Versioning

The version must be kept in sync in three places:

- `Version` and `PackageVersion` in `Skrib/Skrib.csproj`
- `Version` in `Skrib/Package.appxmanifest`

Current version: **1.0.6.0**

## 🔏 Local Packaging and Signing

- Local test packages are signed with the development certificate `Skrib/Skrib_TemporaryKey.pfx`. This file is git-ignored and exported without a password.
- Its subject must match the `Publisher` in `Package.appxmanifest`.
- Trust the `.cer` generated next to the package (`AppPackages/*_Test/`) before installing it.
- Without the `.pfx`, the project still builds but the package is unsigned.
- Store submissions are signed by Microsoft after publication.

## 🤝 Contributing

Want to help? Read [Contributing](CONTRIBUTING.md) for the guidelines, the setup steps and how to submit a change.