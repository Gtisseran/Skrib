# Skrib

Skrib is a lightweight Windows text editor built with WinUI 3.

It is designed for quick note-taking and simple editing on Windows 10 and Windows 11. The app includes:

- plain-text editing, with support for `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, source code formats and more
- a rendered Markdown preview
- find and replace with a match counter
- a recent files menu
- editor text zoom via Ctrl+mouse wheel or the View menu
- optional word wrap and editor transparency
- light, dark, and system theme options
- Mica and Acrylic window backgrounds
- French, English and Spanish interface languages
- Microsoft Store rating link

Skrib is intended to be a fast and distraction-free writing tool for everyday use.

Skrib is available exclusively from the [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k). Updates are automatically distributed through the Microsoft Store. GitHub releases do not provide installers for this app package.

## Requirements

To build and run Skrib from source you need:

- Windows 10 version 1809 (build 17763) or later, or Windows 11 (the package manifest declares build 17763 as its minimum; the project targets `net8.0-windows10.0.19041.0`)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 or later with the **.NET Desktop Development** workload (recommended), or any editor plus the .NET SDK for command-line builds
- [Git](https://git-scm.com/downloads)
- Windows **Developer Mode** enabled (Settings > System > For developers) so the MSIX package can be deployed for debugging
- The Windows App SDK (currently 1.8) is restored automatically from NuGet, no manual install needed

## Getting started

Clone the repository:

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

Build the app (a platform must be specified, `AnyCPU` is not supported for packaging):

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Supported platforms: `x64`, `x86`, `arm64` (see `RuntimeIdentifiers` in `Skrib/Skrib.csproj`). To run the unit tests:

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

To create a Release build and package using the project configuration:

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

To debug with the UI, Hot Reload, and the designer, open `Skrib/Skrib.csproj` in Visual Studio 2022 and press `F5`.

## Project layout

- `Skrib/MainWindow.xaml(.cs)` - editor, menus, settings page and status bar
- `Skrib/App.xaml(.cs)` - startup, single-instance handling and file activation
- `Skrib/ResizeHelper.cs` and the other helper classes - resize smoothing, search, recent files, Markdown rendering and translations
- `Skrib/Package.appxmanifest` - identity, file associations and Store metadata
- `Skrib/Assets` - icons, tiles and flags bundled with the package

## Versioning

The public version lives in three places that must stay in sync: `Version` and `PackageVersion` in `Skrib/Skrib.csproj`, and `Version` in `Skrib/Package.appxmanifest`. Current version: `1.0.4.0`.

The package identity matches the Microsoft Store listing. Local test packages are signed with the development certificate `Skrib/Skrib_TemporaryKey.pfx` (git-ignored, exported without a password; its subject must match the `Publisher` in `Package.appxmanifest`). Trust the `.cer` produced next to the package (`AppPackages/*_Test/`) before installing it. Without that `.pfx` the project still builds, just unsigned. Store submissions are signed by Microsoft after publication.
