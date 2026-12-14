<div align="center">
  <img src="docs/assets/logo.png" alt="Shortcut Logo" width="112" height="112" />

  <h1>Shortcut</h1>

  <p>
    <strong>A fast, native Windows 10 &amp; 11 desktop launcher crafted with Fluent Design.</strong><br />
    Instantly search installed apps, files, folders, system commands, favorites, and privacy-first clipboard history from a single keystroke.
  </p>

  <p>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0067C0?style=flat-square&logo=windows11&logoColor=white" alt="Platform Windows 10/11" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 8 WPF" />
    <img src="https://img.shields.io/badge/Storage-SQLite%20Local-003B57?style=flat-square&logo=sqlite&logoColor=white" alt="SQLite Local" />
    <img src="https://img.shields.io/badge/Languages-EN%20%C2%B7%20TR%20%C2%B7%20RU%20%C2%B7%20%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87-2F855A?style=flat-square" alt="Languages" />
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License" /></a>
  </p>

  <p>
    <a href="https://github.com/aliisinne/Shortcut/releases/latest/download/ShortcutSetup.exe">
      <img src="https://img.shields.io/badge/Download%20Installer-ShortcutSetup.exe-0067C0?style=for-the-badge&logo=windows11&logoColor=white" alt="Download Installer" />
    </a>
    &nbsp;
    <a href="https://github.com/aliisinne/Shortcut/releases/latest/download/Shortcut-Portable-win-x64.exe">
      <img src="https://img.shields.io/badge/Download%20Portable-Shortcut.exe-2B2B2B?style=for-the-badge&logo=windows&logoColor=white" alt="Download Portable" />
    </a>
  </p>
</div>

---

## Download & Install

No external `.NET` runtime installation is required — both releases are **self-contained Windows x64 binaries**:

| Package | File | Recommended For |
| :--- | :--- | :--- |
| **Windows Installer** | [`ShortcutSetup.exe`](https://github.com/aliisinne/Shortcut/releases/latest/download/ShortcutSetup.exe) | Most users — modern Windows 11 Fluent setup wizard with MIT License agreement, custom install location, Start with Windows toggle, Start Menu / Desktop shortcuts, 4-language setup, and clean uninstaller in **Windows Settings → Installed Apps**. |
| **Portable Executable** | [`Shortcut-Portable-win-x64.exe`](https://github.com/aliisinne/Shortcut/releases/latest/download/Shortcut-Portable-win-x64.exe) | Running directly without installation. |

Browse all releases on the [Releases page](https://github.com/aliisinne/Shortcut/releases).

---

## Launch Film

<div align="center">
  <a href="https://raw.githubusercontent.com/aliisinne/Shortcut/main/docs/media/Shortcut-Launch-Film-1080p30.mp4">
    <img src="docs/screenshots/launcher-dark.png" alt="Watch Shortcut Launch Film (1080p 30 FPS)" width="780" />
  </a>
  <br />
  <sub>
    <strong><a href="https://raw.githubusercontent.com/aliisinne/Shortcut/main/docs/media/Shortcut-Launch-Film-1080p30.mp4">Watch / Download the 55-second 1080p Launch Film (.mp4)</a></strong>
  </sub>
</div>

---

## Screenshots

<table>
  <tr>
    <td align="center" width="50%">
      <img src="docs/screenshots/launcher-dark.png" alt="Shortcut Launcher — Dark Theme" />
      <br /><sub><b>Global Launcher — Dark Mode</b></sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/screenshots/launcher-light.png" alt="Shortcut Launcher — Light Theme" />
      <br /><sub><b>Global Launcher — Light Mode</b></sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/screenshots/settings-dark.png" alt="Shortcut Settings — General" />
      <br /><sub><b>Settings — General &amp; Language Selector</b></sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/screenshots/settings-light.png" alt="Shortcut Settings — Plugins" />
      <br /><sub><b>Settings — Plugin Architecture</b></sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/screenshots/setup-license.png" alt="Shortcut Setup — MIT License Agreement" />
      <br /><sub><b>Custom Windows 11 Setup — MIT License Agreement</b></sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/screenshots/setup-options.png" alt="Shortcut Setup — Installation Options" />
      <br /><sub><b>Custom Windows 11 Setup — Startup &amp; Integration Options</b></sub>
    </td>
  </tr>
</table>

---

## Highlights

- **Native Windows 11 Fluent Design** — Built with Segoe UI Variable typography, native DWM Acrylic & Mica backdrops, rounded corners, authentic Windows shell icons, and live System / Light / Dark theming.
- **Custom Windows 11 Installer & Uninstaller** — Sleek, dedicated Fluent Setup wizard (`ShortcutSetup.exe`) supporting 4 languages, MIT License confirmation, custom install folder, Start with Windows toggle, Desktop & Start Menu shortcuts, and clean uninstallation via Windows Settings.
- **Universal Instant Search** — Discovers Start Menu shortcuts (`IShellLinkW`), Microsoft Store / UWP apps (`shell:AppsFolder`), and Registry `App Paths`, alongside a lightweight background file & folder indexer with live `FileSystemWatcher` updates.
- **Smart Fuzzy Matching & Frecency** — Acronym matching (`vsc` → Visual Studio Code, `tm` → Task Manager), Damerau-Levenshtein typo tolerance (`notepda` → Notepad), diacritic normalization, and local SQLite frecency ranking.
- **Real Windows Quick Commands** — Lock PC, Calculator, Windows/Sound/Display/Network/Bluetooth/Update Settings, Task Manager, Recycle Bin, System Folders, and confirmed power actions (Sleep, Sign Out, Restart, Shut Down, Empty Recycle Bin).
- **Privacy-First Clipboard History** — Local SQLite history with SHA-256 deduplication, pinning, search, Windows privacy format compliance (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory`), password manager exclusions, and automatic secret-pattern filtering.
- **Favorites & Recent Items** — Pin any app, file, folder, URL, or command with `Alt + P` and manage ordering in Settings.
- **Live Multi-Language Interface** — Switch seamlessly without restarting between **English**, **Türkçe**, **Русский**, and **简体中文**.
- **Extensible Plugin Architecture** — Built-in **Quick Calculator** (`=24*7`) and **Direct Path & URL** plugins plus dynamic loading of external `.NET 8` plugins implementing `IShortcutPlugin`.
- **100% Local & Zero Telemetry** — Every index, setting, and clipboard clip stays strictly on your machine under `%LocalAppData%\Shortcut\`.

---

## Keyboard Shortcuts & Search Prefixes

| Shortcut / Prefix | Action |
| :--- | :--- |
| `Alt + Space` | Toggle Shortcut globally on the active monitor *(customizable)* |
| `Enter` | Launch selected app, file, folder, command, or copy result |
| `Ctrl + Shift + Enter` | Secondary action *(Run as administrator / Open containing folder)* |
| `Alt + P` | Pin or unpin selected item to Favorites |
| `Ctrl + C` | Copy target path or result value to clipboard |
| `Ctrl + ,` | Open Settings |
| `Ctrl + Shift + V` | Open Clipboard History window |
| `Esc` | Cancel confirmation → clear search query → hide launcher |
| `> ` | Scope results to Quick Commands |
| `cb ` / `clip ` | Scope results to Clipboard History |
| `f ` / `file ` | Scope results to Files & Folders |
| `fav ` | Scope results to Pinned Favorites |
| `app ` | Scope results to Installed Applications |
| `= ` | Evaluate math expressions (`= (120 + 45) / 3`, `= sqrt(144)`) |

---

## Supported Languages

Switch languages live in **Settings → General → Language** (and during Setup):

| Language | Code | Native Label |
| :--- | :--- | :--- |
| English | `en` | English |
| Turkish | `tr` | Türkçe |
| Russian | `ru` | Русский |
| Simplified Chinese | `zh-CN` | 简体中文 |

---

## Architecture

```text
Shortcut.slnx
├── src/
│   ├── Shortcut.Core/            # Models, abstractions, FuzzyMatcher, SearchEngine, PluginManager, built-in plugins
│   ├── Shortcut.Infrastructure/  # SQLite repositories, JSON settings, Win32/DWM/COM interop, app & file indexers, providers
│   ├── Shortcut.App/             # WPF UI, Windows 11 Fluent Light/Dark themes, 4-language i18n, MVVM ViewModels, Tray icon
│   └── Shortcut.Setup/           # Custom Windows 11 Fluent Installer & Uninstaller (embedded GZip payload, 4 languages)
├── tests/
│   └── Shortcut.Tests/           # 71 xUnit unit & integration tests (search, SQLite, privacy, indexing, i18n & setup parity)
└── docs/
    ├── assets/logo.png
    └── screenshots/
```

---

## Extending with Plugins

External plugins are standard `.NET 8` class libraries referencing `Shortcut.Core` and implementing `IShortcutPlugin`:

```csharp
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

public sealed class SamplePlugin : IShortcutPlugin
{
    public PluginInfo Metadata { get; } = new()
    {
        Id = "com.example.sample",
        Name = "Sample Plugin",
        Version = "1.0.0",
        Description = "Adds custom search results to Shortcut."
    };

    public Task InitializeAsync(PluginContext context, CancellationToken ct) => Task.CompletedTask;
    public IReadOnlyList<ISearchProvider> CreateProviders() => new[] { new MySearchProvider() };
    public void Dispose() { }
}
```

Drop the compiled `.dll` into `%LocalAppData%\Shortcut\Plugins` and toggle it anytime in **Settings → Plugins**.

---

## Building from Source

### Prerequisites
- Windows 10 (1903+) or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Clone, Test & Run
```powershell
git clone https://github.com/aliisinne/Shortcut.git
cd Shortcut

# Run all 71 automated tests
dotnet test Shortcut.slnx -c Release

# Launch Shortcut
dotnet run --project src/Shortcut.App/Shortcut.App.csproj
```

### Build Portable Binary & Custom Setup Installer
```powershell
# 1. Publish standalone Shortcut.exe
dotnet publish src/Shortcut.App/Shortcut.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o dist/Shortcut-win-x64

# 2. Compress payload and publish standalone ShortcutSetup.exe
New-Item -ItemType Directory -Force -Path src/Shortcut.Setup/Payload | Out-Null
$in = [IO.File]::OpenRead("dist/Shortcut-win-x64/Shortcut.exe")
$out = [IO.File]::Create("src/Shortcut.Setup/Payload/ShortcutPayload.gz")
$gz = New-Object IO.Compression.GZipStream($out, [IO.Compression.CompressionLevel]::Optimal)
$in.CopyTo($gz); $gz.Dispose(); $out.Dispose(); $in.Dispose()

dotnet publish src/Shortcut.Setup/Shortcut.Setup.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o dist/release
```

---

## Known Limitations

- Clipboard History currently captures Unicode text entries (images and file-drop payloads are skipped in v1.0).
- File indexing scans configured user libraries (bounded depth & file count) to keep Windows responsive without requiring elevated NTFS MFT permissions.
- Native DWM Mica/Acrylic backdrops require Windows 11 22H2 (Build 22621+); Windows 10 gracefully falls back to solid Fluent surfaces.

---

## License

Released under the [MIT License](LICENSE).
