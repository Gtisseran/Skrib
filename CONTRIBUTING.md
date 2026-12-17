# Contributing to Skrib

Thank you for your interest in Skrib. Bug reports, fixes, new features and translations are welcome.

## Before you start

- For a bug, open an issue that describes what happens and what you expected.
- For a new feature or a big change, open an issue first so we can agree on the approach before you write code.
- Do not report a security problem in a public issue. Contact the maintainer privately.

## Development setup

Skrib is a WinUI 3 app for Windows. The requirements are listed in the [README](README.md#requirements).

All commands below run from the root of the repository.

Build the app in Debug mode:

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Run the unit tests before you push your change:

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

## Project layout

- `Skrib/` contains the app: the XAML views and the C# code.
- `Skrib.Tests/` contains the xUnit tests.
- `Skrib.slnx` is the solution file for Visual Studio.
- The helpers that have no WinUI dependency (search, Markdown model, translations, file codec, line diff...) are compiled directly into the test project. Keep them free of WinUI types so the tests can run without the Windows App SDK.

## Code guidelines

- Match the style of the code around your change.
- Keep the UI text in `Skrib/UiStrings.cs`, with one translation per language (English, French, Spanish). Do not write text directly in the UI.
- Keep `Nullable` enabled. The project uses nullable reference types.
- Keep the explanation comments short and useful.
- Do not commit build output, `bin/`, `obj/`, `AppPackages/`, or certificate files. The `.gitignore` already covers them.

## Tests

- Add or update a test in `Skrib.Tests/` when you change logic that has a test.
- If you add a test for a helper in `Skrib/`, add the source file to the `Skrib.Tests/Skrib.Tests.csproj` file if it is not there yet.
- Run the full test suite before you open a pull request.

## Translations

To add a new text, add an entry to `UiStrings.All` with the English, French and Spanish values, then use its id with `S("your.id")` in the UI. The tests check that no translation is empty and that every id used in `MainWindow.xaml.cs` exists.

If you want to add a new interface language, open an issue first. The tests in `TranslationCoverageTests.cs` and `LanguageHelper.cs` also need the new language.

## Submitting a change

1. Fork the repository and create a branch from `main`.
2. Make your change and run the tests.
3. Commit your change with a clear message. The history uses short messages like `fix: ...` or `feat: ...`.
4. Push your branch and open a pull request. Describe what you changed and why.
5. Link the issue that your pull request solves.

By contributing, you agree that your contribution is released under the [MIT License](LICENSE).
