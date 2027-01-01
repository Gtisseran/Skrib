<div align="center">

[English](../README.md) · [Français](README.fr.md) · [Español](README.es.md) · [Deutsch](README.de.md) · [Português (Brasil)](README.pt.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · **简体中文**

<img src="ico.png" alt="Skrib 徽标" width="220" />

# Skrib

一款轻量级 Windows 文本编辑器，适合快速记事和简单编辑。

使用 WinUI 3 构建，支持 Windows 10 和 Windows 11。

[在 Microsoft Store 获取](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ 功能

- 编辑 `.txt`、`.md`、`.json`、`.csv`、`.log`、`.xml`、`.yaml`、`.ini`、源代码等纯文本文件
- Markdown 渲染预览
- 查找和替换，并显示匹配数量
- 最近文件菜单
- 编辑器文字缩放（Ctrl + 鼠标滚轮，或使用“视图”菜单）
- 可选自动换行和编辑器背景透明度
- 浅色、深色和系统主题
- Mica 和 Acrylic 窗口背景
- 界面语言：法语、英语、西班牙语、德语、巴西葡萄牙语、日语、韩语、简体中文
- Microsoft Store 评分链接

## 📸 截图

| 浅色 | 深色 |
| --- | --- |
| ![浅色主题下的 Skrib（英文界面）](screenshots/en/screenshot-light-en.png) | ![深色主题下的 Skrib（英文界面）](screenshots/en/screenshot-dark-en.png) |

| 设置 | 语言 | Markdown 预览 |
| --- | --- | --- |
| ![设置（英文界面）](screenshots/en/screenshot-settings-en.png) | ![语言选择器（英文界面）](screenshots/en/screenshot-languages-en.png) | ![Markdown 预览（英文界面）](screenshots/en/screenshot-preview-en.png) |

## 📦 安装

Skrib 仅通过 [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k) 提供。更新会通过 Store 自动推送。

> GitHub Releases 不提供安装程序。

## 🛠️ 环境要求

从源代码构建并运行 Skrib 需要：

- Windows 10 版本 1809（内部版本 17763）或更高版本，或 Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 或更高版本，并安装 **.NET 桌面开发**工作负载（推荐）；也可以使用任何已安装 .NET SDK 的编辑器
- [Git](https://git-scm.com/downloads)
- 启用 Windows **开发人员模式**（设置 > 系统 > 开发人员），调试时部署 MSIX 包需要此设置
- Windows App SDK 1.8（通过 NuGet 自动还原）

目标框架：`net8.0-windows10.0.19041.0`

## 🚀 快速开始

克隆仓库：

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

构建应用。打包不支持 `AnyCPU`，因此必须指定平台：

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

支持的平台：`x64`、`x86`、`arm64`（参见 `Skrib/Skrib.csproj` 中的 `RuntimeIdentifiers`）。

创建 Release 构建：

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

运行单元测试：

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

若要使用 UI、Hot Reload 和设计器进行调试，请在 Visual Studio 2022 中打开 `Skrib/Skrib.csproj` 并按 `F5`。

## 🗂️ 项目结构

| 路径 | 说明 |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | 编辑器、菜单、设置页面和状态栏 |
| `Skrib/App.xaml(.cs)` | 启动、单实例处理和文件激活 |
| `Skrib/ResizeHelper.cs` 等辅助文件 | 窗口缩放平滑处理、搜索、最近文件、Markdown 渲染和翻译 |
| `Skrib/Package.appxmanifest` | 应用标识、文件关联和 Store 元数据 |
| `Skrib/Assets` | 随程序包提供的图标、磁贴和标志 |

## 🔢 版本

以下三个位置的版本号必须保持一致：

- `Skrib/Skrib.csproj` 中的 `Version` 和 `PackageVersion`
- `Skrib/Package.appxmanifest` 中的 `Version`

当前版本：**1.0.6.0**

## 🔏 本地打包和签名

- 本地测试包使用开发证书 `Skrib/Skrib_TemporaryKey.pfx` 签名。该文件已加入 Git 忽略规则，导出时不设密码。
- 证书主题必须与 `Package.appxmanifest` 中的 `Publisher` 一致。
- 安装前，请信任程序包旁生成的 `.cer` 文件（`AppPackages/*_Test/`）。
- 没有 `.pfx` 时仍可构建项目，但生成的程序包不会签名。
- 提交到 Store 的程序包会在发布后由 Microsoft 签名。

## 🤝 参与贡献

欢迎参与！请阅读 [Contributing](../CONTRIBUTING.md)，了解贡献指南、环境配置步骤和提交更改的方法。
