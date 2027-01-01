<div align="center">

[English](../README.md) · [Français](README.fr.md) · [Español](README.es.md) · [Deutsch](README.de.md) · **Português (Brasil)** · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-CN.md)

<img src="ico.png" alt="Logotipo do Skrib" width="220" />

# Skrib

Um editor de texto leve para Windows, para notas rápidas e edição simples.

Feito com WinUI 3 para Windows 10 e Windows 11.

[Baixe na Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ Funcionalidades

- Edição de texto simples para `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, código-fonte e mais
- Visualização renderizada de Markdown
- Localizar e substituir com contador de correspondências
- Menu de arquivos recentes
- Zoom do texto do editor (Ctrl + roda do mouse ou menu Exibir)
- Quebra automática de linha e transparência do editor opcionais
- Temas claro, escuro e do sistema
- Fundos de janela Mica e Acrílico
- Idiomas da interface: francês, inglês, espanhol, alemão, português do Brasil, japonês, coreano e chinês simplificado
- Link para avaliar no Microsoft Store

## 📸 Capturas de tela

| Claro | Escuro |
| --- | --- |
| ![Skrib no tema claro](screenshots/pt/screenshot-light-pt.png) | ![Skrib no tema escuro](screenshots/pt/screenshot-dark-pt.png) |

| Configurações | Idioma | Visualização de Markdown |
| --- | --- | --- |
| ![Configurações](screenshots/pt/screenshot-settings-pt.png) | ![Seletor de idioma](screenshots/pt/screenshot-languages-pt.png) | ![Visualização de Markdown](screenshots/pt/screenshot-preview-pt.png) |

## 📦 Instalação

O Skrib está disponível exclusivamente na [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k). As atualizações são entregues automaticamente pela Store.

> As versões do GitHub não oferecem instaladores.

## 🛠️ Requisitos

Para compilar e executar o Skrib a partir do código-fonte:

- Windows 10 versão 1809 (build 17763) ou posterior, ou Windows 11
- [SDK .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 ou posterior com a carga de trabalho **Desenvolvimento para Desktop .NET** (recomendado), ou qualquer editor com o SDK .NET
- [Git](https://git-scm.com/downloads)
- **Modo de Desenvolvedor** do Windows ativado (Configurações > Sistema > Para desenvolvedores), necessário para implantar o pacote MSIX durante a depuração
- Windows App SDK 1.8 (restaurado automaticamente do NuGet)

Framework de destino: `net8.0-windows10.0.19041.0`

## 🚀 Primeiros passos

Clone o repositório:

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

Compile o aplicativo. Uma plataforma deve ser especificada, pois `AnyCPU` não é suportado para o empacotamento:

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Plataformas suportadas: `x64`, `x86`, `arm64` (veja `RuntimeIdentifiers` em `Skrib/Skrib.csproj`).

Crie uma compilação Release:

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

Execute os testes de unidade:

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

Para depurar com a interface, Hot Reload e o designer, abra `Skrib/Skrib.csproj` no Visual Studio 2022 e pressione `F5`.

## 🗂️ Estrutura do projeto

| Caminho | Descrição |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | Editor, menus, página de configurações e barra de status |
| `Skrib/App.xaml(.cs)` | Inicialização, instância única e ativação de arquivos |
| `Skrib/ResizeHelper.cs` e outros auxiliares | Suavização do redimensionamento, busca, arquivos recentes, renderização de Markdown, traduções |
| `Skrib/Package.appxmanifest` | Identidade, associações de arquivos e metadados da Store |
| `Skrib/Assets` | Ícones, blocos e bandeiras incluídos no pacote |

## 🔢 Versão

A versão deve ser mantida igual em três lugares:

- `Version` e `PackageVersion` em `Skrib/Skrib.csproj`
- `Version` em `Skrib/Package.appxmanifest`

Versão atual: **1.0.6.0**

## 🔏 Empacotamento e assinatura locais

- Pacotes de teste locais são assinados com o certificado de desenvolvimento `Skrib/Skrib_TemporaryKey.pfx`. Esse arquivo é ignorado pelo Git e exportado sem senha.
- O assunto deve corresponder ao `Publisher` em `Package.appxmanifest`.
- Confie no `.cer` gerado ao lado do pacote (`AppPackages/*_Test/`) antes de instalá-lo.
- Sem o `.pfx`, o projeto ainda compila, mas o pacote não é assinado.
- Os envios à Store são assinados pela Microsoft após a publicação.

## 🤝 Contribuir

Quer ajudar? Leia [Contributing](../CONTRIBUTING.md) para conhecer as diretrizes, as etapas de configuração e como enviar uma alteração.
