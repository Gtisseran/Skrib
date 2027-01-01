<div align="center">

[English](../README.md) · [Français](README.fr.md) · [Español](README.es.md) · [Deutsch](README.de.md) · [Português (Brasil)](README.pt.md) · **日本語** · [한국어](README.ko.md) · [简体中文](README.zh-CN.md)

<img src="ico.png" alt="Skrib ロゴ" width="220" />

# Skrib

Windows 向けの軽量なテキストエディターです。メモや簡単な編集に便利です。

Windows 10 および Windows 11 向けに WinUI 3 で開発されています。

[Microsoft Store で入手](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ 機能

- `.txt`、`.md`、`.json`、`.csv`、`.log`、`.xml`、`.yaml`、`.ini`、ソースコードなどのプレーンテキスト編集
- Markdown のプレビュー表示
- 一致件数付きの検索と置換
- 最近使ったファイルのメニュー
- エディターの文字サイズ変更（Ctrl + マウスホイール、または「表示」メニュー）
- 任意の自動折り返しとエディターの背景透過
- ライト、ダーク、システムのテーマ
- Mica と Acrylic のウィンドウ背景
- インターフェイス言語：フランス語、英語、スペイン語、ドイツ語、ブラジルポルトガル語、日本語、韓国語、簡体字中国語
- Microsoft Store での評価リンク

## 📸 スクリーンショット

| ライト | ダーク |
| --- | --- |
| ![ライトテーマの Skrib（英語 UI）](screenshots/en/screenshot-light-en.png) | ![ダークテーマの Skrib（英語 UI）](screenshots/en/screenshot-dark-en.png) |

| 設定 | 言語 | Markdown プレビュー |
| --- | --- | --- |
| ![設定（英語 UI）](screenshots/en/screenshot-settings-en.png) | ![言語選択（英語 UI）](screenshots/en/screenshot-languages-en.png) | ![Markdown プレビュー（英語 UI）](screenshots/en/screenshot-preview-en.png) |

## 📦 インストール

Skrib は [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k) からのみ入手できます。更新は Store から自動的に配信されます。

> GitHub のリリースにはインストーラーは含まれていません。

## 🛠️ 必要条件

ソースコードから Skrib をビルドして実行するには、次の環境が必要です。

- Windows 10 バージョン 1809（ビルド 17763）以降、または Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 以降と **.NET デスクトップ開発**ワークロード（推奨）、または .NET SDK を使える任意のエディター
- [Git](https://git-scm.com/downloads)
- Windows の **開発者モード**（設定 > システム > 開発者向け）を有効化。デバッグ時の MSIX パッケージの配置に必要です。
- Windows App SDK 1.8（NuGet から自動的に復元されます）

ターゲット フレームワーク：`net8.0-windows10.0.19041.0`

## 🚀 はじめに

リポジトリをクローンします。

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

アプリをビルドします。パッケージ化では `AnyCPU` がサポートされないため、プラットフォームの指定が必要です。

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

対応プラットフォーム：`x64`、`x86`、`arm64`（`Skrib/Skrib.csproj` の `RuntimeIdentifiers` を参照）。

Release ビルドを作成します。

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

ユニットテストを実行します。

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

UI、Hot Reload、デザイナーを使ってデバッグするには、Visual Studio 2022 で `Skrib/Skrib.csproj` を開き、`F5` を押します。

## 🗂️ プロジェクト構成

| パス | 説明 |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | エディター、メニュー、設定ページ、ステータスバー |
| `Skrib/App.xaml(.cs)` | 起動、単一インスタンス制御、ファイルの起動処理 |
| `Skrib/ResizeHelper.cs` などのヘルパー | サイズ変更の平滑化、検索、最近使ったファイル、Markdown の描画、翻訳 |
| `Skrib/Package.appxmanifest` | ID、ファイル関連付け、Store メタデータ |
| `Skrib/Assets` | パッケージに含まれるアイコン、タイル、フラグ |

## 🔢 バージョン

バージョンは次の 3 か所で一致させる必要があります。

- `Skrib/Skrib.csproj` の `Version` と `PackageVersion`
- `Skrib/Package.appxmanifest` の `Version`

現在のバージョン：**1.0.6.0**

## 🔏 ローカルでのパッケージ化と署名

- ローカルテスト用パッケージは開発証明書 `Skrib/Skrib_TemporaryKey.pfx` で署名します。このファイルは Git の追跡対象外で、パスワードなしでエクスポートされます。
- 証明書のサブジェクトは `Package.appxmanifest` の `Publisher` と一致させてください。
- インストール前に、パッケージと同じ場所（`AppPackages/*_Test/`）に生成された `.cer` を信頼済みにします。
- `.pfx` がなくてもプロジェクトはビルドできますが、パッケージは署名されません。
- Store に提出したパッケージは公開後に Microsoft が署名します。

## 🤝 コントリビューション

協力したい場合は、ガイドライン、環境構築、変更の提案方法について [Contributing](../CONTRIBUTING.md) をご覧ください。
