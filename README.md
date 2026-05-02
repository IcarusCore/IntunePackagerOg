# Intune Packager

A professional Windows desktop application for packaging Win32 apps for Microsoft Intune deployment. Wraps Microsoft's official `IntuneWinAppUtil.exe` and adds rich installer analysis, automatic detection-rule generation, package management, batch processing, audit logging, and a modern cyberpunk-themed UI.

![.NET 8](https://img.shields.io/badge/.NET-8.0-purple)
![WPF](https://img.shields.io/badge/WPF-Windows-blue)
![License](https://img.shields.io/badge/License-MIT-green)

## Features

### 📦 Packaging
- **Drag-and-drop** source folder or installer file in the wizard
- 5-step wizard: Source → Analyze → Configure → Detection → Package
- Optional **pre/post-install PowerShell scripts** stored alongside the package
- Output `.intunewin` is **automatically validated** after creation
- Real-time progress with detailed log output
- Cancellable operations

### 📚 Batch Processing
- Drop a folder or multiple installer files
- Auto-discovers MSI/EXE/MSP/MSIX/APPX
- Per-item status (Pending → Analyzing → Packaging → Success/Failed)
- Selectable items, cancellable

### 🔍 Analysis
- **MSI analyzer** — extracts product/upgrade/package codes, properties, features, registry, files, install location
- **EXE analyzer** — detects Inno Setup, NSIS, InstallShield, WiX Burn, generic
- Authenticode signature inspection (offline by default; online revocation opt-in via Settings)
- SHA256 hashing
- Size optimization recommendations

### 🎯 Detection Rules
- Auto-generated rules: MSI Product Code, file/folder, registry, comprehensive PowerShell script
- Detection script properly escapes single quotes, translates env vars to PowerShell syntax, handles ARP fallback by display name

### 📋 Templates
- 11 built-in templates: Chrome, Firefox, 7-Zip, Notepad++, VS Code, Adobe Reader, VLC, PuTTY, WinSCP, Git, Microsoft 365 Apps, Zoom
- **Full CRUD** — create, edit, delete user templates
- **Import/export** templates as JSON
- Auto-matches templates by source filename pattern

### 📊 Package Management
- SQLite database for tracking all packaged apps and versions
- **History view** with full-text search (by name, publisher, source file, MSI Product Code)
- **Per-package detail window** showing versions, detection rules, and install scripts
- Per-version compression ratio, packaging time, output hash

### 📝 Audit Log
- Records every package create/delete, template change, settings change, import/export
- Username, computer name, success/failure, and timestamps
- Toggleable via Settings

### ⚙️ Settings
- Persisted in the SQLite database (survives reinstalls)
- Output folder, IntuneWinAppUtil path, signature validation, online revocation, audit logging, package validation, etc.
- **Auto-download IntuneWinAppUtil** directly from Microsoft's GitHub (Authenticode-verified)

### 🎨 UI
- Cyberpunk-themed dark interface (cyan/magenta accents)
- WPF + MVVM (CommunityToolkit.Mvvm) + dependency injection
- Drag-and-drop in Wizard, Batch Process, and Analyze views

## Requirements

- **Windows 10/11** (64-bit)
- **.NET 8.0 Runtime** (or SDK to build)
- **IntuneWinAppUtil.exe** — auto-downloaded by the app on demand, or specify your own path in Settings

## Quick Start

### Option 1 — Build from source

```bash
git clone https://github.com/yourusername/IntunePackager.git
cd IntunePackager
dotnet build IntunePackager.sln -c Release
dotnet run --project src/IntunePackager.UI/IntunePackager.UI.csproj
```

### Option 2 — Publish self-contained

```bash
dotnet publish src/IntunePackager.UI/IntunePackager.UI.csproj -c Release -r win-x64 --self-contained -o ./publish
```

On first launch, open **Settings** and click **Auto-Download** to fetch IntuneWinAppUtil from Microsoft. The download is verified to be Authenticode-signed by Microsoft before being saved.

## Project Structure

```
IntunePackager/
├── LICENSE
├── README.md
├── IntunePackager.sln
├── Directory.Build.props
├── build.bat
└── src/
    ├── IntunePackager.Core/
    │   ├── Analysis/                 # MSI / EXE / detector / coordinator
    │   ├── Audit/                    # AuditLogger
    │   ├── Database/                 # EF Core context, models, seeder
    │   ├── Detection/                # Detection rule generator
    │   ├── Packaging/                # IntuneWinAppUtil wrapper, validator, repository
    │   ├── Security/                 # Hashing, path validation, signatures
    │   ├── Settings/                 # SettingsService + key constants
    │   ├── Templates/                # TemplateService
    │   └── Tools/                    # IntuneWinAppUtil downloader
    ├── IntunePackager.UI/            # WPF application
    │   ├── Converters/
    │   ├── Services/
    │   ├── Themes/
    │   ├── ViewModels/               # one file per VM
    │   └── Views/                    # one file per view (.xaml + .xaml.cs)
    └── IntunePackager.Tests/         # xUnit tests
```

## Usage

### Package an Application

1. Click **Package App** in the sidebar
2. **Step 1** — Drag a folder onto the drop zone, or browse to a source folder + setup file
3. **Step 2** — Review the auto-detected installer type, version, signature, etc.
4. **Step 3** — Edit name, publisher, version, install/uninstall commands. Optionally add pre/post-install PowerShell scripts.
5. **Step 4** — Review the auto-generated PowerShell detection script (copy or save to disk)
6. **Step 5** — Select output folder and create the package; the resulting `.intunewin` is validated automatically

### Use the Detection Script

Copy the script from Step 4 into Intune Admin Center under **Apps → Windows → Your app → Detection rules → Use a custom detection script**.

### Batch Processing

1. Click **Batch Process** in the sidebar
2. Drop a folder of installers (or multiple files), or browse to one
3. Select an output folder
4. Click **Process All** — each item creates its own subfolder with a `.intunewin` file and is saved to the database

### Templates

The Templates view supports full create/edit/delete for user templates, plus JSON import/export. Built-in templates are read-only. Templates auto-match against installer filenames during the wizard, pre-filling configuration fields.

### Settings

All settings are persisted in `%LocalAppData%\IntunePackager\packages.db`. Notable toggles:

- **Validate Authenticode signatures** — read the certificate of every analyzed installer
- **Online revocation check (CRL/OCSP)** — disabled by default; enable only if you accept network calls during analysis
- **Validate package after creation** — re-open the produced `.intunewin` and inspect its `Detection.xml`
- **Audit logging** — enable/disable persistent operation logging
- **Auto-generate detection rules** — toggle automatic rule generation in the wizard

## Security

- **Offline by default** — no network calls during analysis. Online certificate revocation must be explicitly enabled in Settings.
- **FIPS-compliant SHA256** hashing for all installers and produced packages
- **Authenticode signature verification** before trusting the auto-downloaded IntuneWinAppUtil (only accepts a Microsoft-signed binary)
- **Path traversal prevention** in the path validator
- **Audit logging** of all destructive operations (package/template/script create/delete, settings changes, imports/exports)
- **No elevation required** — the application runs as the current user

## Configuration

Settings are stored in:

```
%LocalAppData%\IntunePackager\
├── packages.db          # SQLite database (packages, versions, templates, settings, audit log)
├── logs\                # Daily-rotated Serilog files (30-day retention)
└── Tools\
    └── IntuneWinAppUtil.exe  # If you used the auto-download
```

## Supported Installer Types

| Type           | Detection | Default Silent Args                        |
|----------------|-----------|--------------------------------------------|
| MSI            | Full      | `/qn /norestart ALLUSERS=1`                |
| Inno Setup     | Full      | `/VERYSILENT /NORESTART /SP- /SUPPRESSMSGBOXES` |
| NSIS           | Full      | `/S`                                       |
| InstallShield  | Partial   | `/s /v"/qn /norestart"`                    |
| WiX Burn       | Full      | `/quiet /norestart`                        |
| MSIX/APPX      | Full      | (handled by Intune)                        |
| Generic EXE    | Basic     | `/S /silent /quiet /q /passive`            |

## Development

### Prerequisites

- Visual Studio 2022 or VS Code
- .NET 8.0 SDK
- Windows 10/11

### Commands

```bash
dotnet restore
dotnet build
dotnet test
dotnet run --project src/IntunePackager.UI
```

### Adding a New Built-in Template

Edit `src/IntunePackager.Core/Database/TemplateSeeder.cs` and add a new entry to the `BuiltInTemplates` collection. New seeds are upserted at startup keyed by `Name` — adding more later won't conflict with user-created templates.

## Troubleshooting

### IntuneWinAppUtil not found
1. Open **Settings**
2. Click **⬇ Auto-Download**, OR
3. Click **Browse** and select an existing `IntuneWinAppUtil.exe`

### Database errors
The app no longer auto-deletes the database on errors. If you need a fresh start, manually delete:
```
%LocalAppData%\IntunePackager\packages.db
```

### Packaging fails
- Check the log output in Step 5 of the wizard
- Verify your source folder contains the setup file
- For non-quiet operations, disable "Quiet mode by default" in Settings

## License

MIT — see [LICENSE](LICENSE).

## Acknowledgments

- Microsoft for the [Win32 Content Prep Tool](https://github.com/microsoft/Microsoft-Win32-Content-Prep-Tool)
- [WiX Toolset](https://wixtoolset.org/) for the MSI parsing library
- [PeNet](https://github.com/secana/PeNet) for PE file analysis
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) for the source-generator-based MVVM helpers
