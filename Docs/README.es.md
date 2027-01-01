<div align="center">

[English](../README.md) · [Français](README.fr.md) · **Español** · [Deutsch](README.de.md) · [Português (Brasil)](README.pt.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-CN.md)

<img src="ico.png" alt="Logotipo de Skrib" width="220" />

# Skrib

Un editor de texto ligero para Windows, para notas rápidas y edición sencilla.

Hecho con WinUI 3 para Windows 10 y Windows 11.

[Obtenerlo en Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k)

</div>

---

## ✨ Funciones

- Edición de texto sin formato para `.txt`, `.md`, `.json`, `.csv`, `.log`, `.xml`, `.yaml`, `.ini`, código fuente y más
- Vista previa de Markdown renderizada
- Buscar y reemplazar con contador de coincidencias
- Menú de archivos recientes
- Zoom del texto del editor (Ctrl + rueda del ratón, o menú Ver)
- Ajuste de línea y transparencia del editor opcionales
- Temas claro, oscuro y del sistema
- Fondos de ventana Mica y Acrylic
- Idiomas de la interfaz: francés, inglés, español, alemán, portugués de Brasil, japonés, coreano y chino simplificado
- Enlace para valorar la aplicación en Microsoft Store

## 📸 Capturas

| Claro | Oscuro |
| --- | --- |
| ![Skrib en tema claro](screenshots/es/screenshot-light-es.png) | ![Skrib en tema oscuro](screenshots/es/screenshot-dark-es.png) |

| Configuración | Idioma | Vista previa de Markdown |
| --- | --- | --- |
| ![Configuración](screenshots/es/screenshot-settings-es.png) | ![Selector de idioma](screenshots/es/screenshot-languages-es.png) | ![Vista previa de Markdown](screenshots/es/screenshot-preview-es.png) |

## 📦 Instalación

Skrib está disponible solo en [Microsoft Store](https://apps.microsoft.com/detail/9p9tb8st018k). Las actualizaciones se entregan automáticamente a través de la Store.

> Las versiones de GitHub no incluyen instaladores.

## 🛠️ Requisitos

Para compilar y ejecutar Skrib desde el código fuente:

- Windows 10 versión 1809 (build 17763) o posterior, o Windows 11
- [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) 17.8 o posterior con la carga de trabajo **Desarrollo de escritorio .NET** (recomendado), o cualquier editor con el SDK de .NET
- [Git](https://git-scm.com/downloads)
- El **modo Desarrollador** de Windows activado (Configuración > Sistema > Para programadores), necesario para implementar el paquete MSIX al depurar
- Windows App SDK 1.8 (restaurado automáticamente desde NuGet)

Framework de destino: `net8.0-windows10.0.19041.0`

## 🚀 Primeros pasos

Clonar el repositorio:

```powershell
git clone https://github.com/Gtisseran/Skrib.git
cd Skrib
```

Compilar la aplicación. Se debe indicar una plataforma, porque `AnyCPU` no se admite para el empaquetado:

```powershell
dotnet build Skrib/Skrib.csproj -c Debug -p:Platform=x64
```

Plataformas admitidas: `x64`, `x86`, `arm64` (ver `RuntimeIdentifiers` en `Skrib/Skrib.csproj`).

Crear una compilación Release:

```powershell
dotnet build Skrib/Skrib.csproj -c Release -p:Platform=x64
```

Ejecutar las pruebas unitarias:

```powershell
dotnet test Skrib.Tests/Skrib.Tests.csproj
```

Para depurar con la interfaz, Hot Reload y el diseñador, abrir `Skrib/Skrib.csproj` en Visual Studio 2022 y pulsar `F5`.

## 🗂️ Estructura del proyecto

| Ruta | Descripción |
| --- | --- |
| `Skrib/MainWindow.xaml(.cs)` | Editor, menús, página de configuración y barra de estado |
| `Skrib/App.xaml(.cs)` | Inicio, instancia única y apertura de archivos |
| `Skrib/ResizeHelper.cs` y otros auxiliares | Suavizado del cambio de tamaño, búsqueda, archivos recientes, renderizado de Markdown, traducciones |
| `Skrib/Package.appxmanifest` | Identidad, asociaciones de archivos y metadatos de la Store |
| `Skrib/Assets` | Iconos, mosaicos y banderas incluidos en el paquete |

## 🔢 Versión

La versión debe coincidir en tres lugares:

- `Version` y `PackageVersion` en `Skrib/Skrib.csproj`
- `Version` en `Skrib/Package.appxmanifest`

Versión actual: **1.0.6.0**

## 🔏 Empaquetado y firma locales

- Los paquetes de prueba locales se firman con el certificado de desarrollo `Skrib/Skrib_TemporaryKey.pfx`. Este archivo está ignorado por Git y se exporta sin contraseña.
- Su sujeto debe coincidir con el `Publisher` de `Package.appxmanifest`.
- Confiar en el `.cer` generado junto al paquete (`AppPackages/*_Test/`) antes de instalarlo.
- Sin el `.pfx`, el proyecto se compila igualmente, pero el paquete no está firmado.
- Las publicaciones en la Store las firma Microsoft después de la publicación.

## 🤝 Contribuir

¿Quieres ayudar? Lee [Contributing](../CONTRIBUTING.md) para conocer las normas, los pasos de instalación y cómo enviar un cambio.
