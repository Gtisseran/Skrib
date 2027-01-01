<div align="center">

[English](../README.md) · [Français](README.fr.md) · [Español](README.es.md) · [Deutsch](README.de.md) · [Português (Brasil)](README.pt.md) · [日本語](README.ja.md) · **한국어** · [简体中文](README.zh-CN.md)

<img src="ico.png" alt="Skrib 로고" width="220" />

# Skrib

빠른 메모와 간단한 편집을 위한 가벼운 Windows 텍스트 편집기입니다.

Windows 10 및 Windows 11용 WinUI 3으로 제작되었습니다.

[Microsoft Store에서 다운로드](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ 기능

- `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, 소스 코드 등의 일반 텍스트 편집
- Markdown 렌더링 미리 보기
- 일치 항목 수를 표시하는 찾기 및 바꾸기
- 최근 파일 메뉴
- 편집기 글꼴 크기 조정 (Ctrl + 마우스 휠 또는 보기 메뉴)
- 선택적 자동 줄 바꿈 및 편집기 배경 투명도
- 밝게, 어둡게, 시스템 테마
- Mica 및 Acrylic 창 배경
- 인터페이스 언어: 프랑스어, 영어, 스페인어, 독일어, 브라질 포르투갈어, 일본어, 한국어, 중국어 간체
- Microsoft Store 평가 링크

## 📸 스크린샷

| 밝은 테마 | 어두운 테마 |
| --- | --- |
| ![밝은 테마의 Skrib (영어 UI)](screenshots/en/screenshot-light-en.png) | ![어두운 테마의 Skrib (영어 UI)](screenshots/en/screenshot-dark-en.png) |

| 설정 | 언어 | Markdown 미리 보기 |
| --- | --- | --- |
| ![설정 (영어 UI)](screenshots/en/screenshot-settings-en.png) | ![언어 선택 (영어 UI)](screenshots/en/screenshot-languages-en.png) | ![Markdown 미리 보기 (영어 UI)](screenshots/en/screenshot-preview-en.png) |

## 📦 설치

Skrib는 [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k)에서만 제공됩니다. 업데이트는 Store를 통해 자동으로 전달됩니다.

> GitHub 릴리스에는 설치 프로그램이 포함되어 있지 않습니다.

## 🛠️ 요구 사항

소스 코드에서 Skrib를 빌드하고 실행하려면 다음이 필요합니다.

- Windows 10 버전 1809 (빌드 17763) 이상 또는 Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- **.NET 데스크톱 개발** 워크로드가 포함된 [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 이상 (권장) 또는 .NET SDK를 사용할 수 있는 편집기
- [Git](https://git-scm.com/downloads)
- Windows **개발자 모드** 활성화 (설정 > 시스템 > 개발자용). 디버깅용 MSIX 패키지 배포에 필요합니다.
- Windows App SDK 1.8 (NuGet에서 자동 복원)

대상 프레임워크: `net8.0-windows10.0.19041.0`

## 🚀 시작하기

저장소를 복제합니다.

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

앱을 빌드합니다. 패키징에는 `AnyCPU`가 지원되지 않으므로 플랫폼을 지정해야 합니다.

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

지원 플랫폼: `x64`, `x86`, `arm64` (`Skrib/Skrib.csproj`의 `RuntimeIdentifiers` 참조).

Release 빌드를 만듭니다.

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

단위 테스트를 실행합니다.

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

UI, Hot Reload 및 디자이너를 사용해 디버깅하려면 Visual Studio 2022에서 `Skrib/Skrib.csproj`를 열고 `F5`를 누릅니다.

## 🗂️ 프로젝트 구성

| 경로 | 설명 |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | 편집기, 메뉴, 설정 페이지 및 상태 표시줄 |
| `Skrib/App.xaml(.cs)` | 시작, 단일 인스턴스 처리 및 파일 활성화 |
| `Skrib/ResizeHelper.cs` 및 기타 도우미 | 창 크기 변경 보정, 검색, 최근 파일, Markdown 렌더링, 번역 |
| `Skrib/Package.appxmanifest` | 앱 ID, 파일 연결 및 Store 메타데이터 |
| `Skrib/Assets` | 패키지에 포함된 아이콘, 타일 및 플래그 |

## 🔢 버전

버전은 다음 세 곳에서 동일하게 유지해야 합니다.

- `Skrib/Skrib.csproj`의 `Version` 및 `PackageVersion`
- `Skrib/Package.appxmanifest`의 `Version`

현재 버전: **1.0.6.0**

## 🔏 로컬 패키징 및 서명

- 로컬 테스트 패키지는 개발 인증서 `Skrib/Skrib_TemporaryKey.pfx`로 서명합니다. 이 파일은 Git에서 제외되며 암호 없이 내보내집니다.
- 인증서 주체는 `Package.appxmanifest`의 `Publisher`와 일치해야 합니다.
- 설치 전에 패키지 옆에 생성된 `.cer` (`AppPackages/*_Test/`)를 신뢰해야 합니다.
- `.pfx`가 없어도 프로젝트는 빌드되지만 패키지는 서명되지 않습니다.
- Store 제출 패키지는 게시 후 Microsoft가 서명합니다.

## 🤝 기여

기여하고 싶으신가요? 지침, 설정 방법 및 변경 사항 제안 방법은 [Contributing](../CONTRIBUTING.md)을 참고하세요.
