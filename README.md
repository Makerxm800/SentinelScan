# 🛡️ SentinelScan v6.1.0

**SentinelScan** is an open-source, 100% offline heuristic PC security scanner and system inspection desktop application built with **C# and Windows Forms (.NET 8)**.

It provides transparent file heuristics, a reversible SHA-256 verified Quarantine Vault, real-time folder watching, process and startup inspection, active socket visibility, a multi-pass file shredder, and a built-in **GitHub Release Update Checker** — with **zero telemetry and zero external NuGet dependencies**.

---

## ✨ Features

### 📊 Dashboard
- **At-a-Glance Metrics** — Tracks *Files scanned*, *Findings*, *Critical* detections, and *Quarantined* items with color-coded status cards.
- **One-Click Scan Modes** — Launch **Quick Scan**, **Deep Scan**, or **Custom** folder scans directly from the home view.
- **Mounted Device Cards** — Automatically detects mounted local and removable volumes (`C:`, USB drives, secondary disks), displaying real capacity usage bars with **Open** and **Scan** actions.
- **Quick Shortcuts** — Jump straight to **Real-time**, **Quarantine**, **Tools**, or **Check Updates**.

### 🔄 Built-in Check for Updates
- **One-Click Update Verification** — Click **Check for Updates** from the top header bar (`↻`), **Dashboard** shortcuts, **Settings**, or the **About** tab to query official [GitHub Releases](https://github.com/Makerxm800/SentinelScan/releases) (`api.github.com/repos/Makerxm800/SentinelScan/releases/latest` with `version.json` fallback).
- **Safe & Transparent** — Compares semantic versions (`v6.1.0`), previews release notes, and opens the official release page in your browser without silently downloading or running unsigned executables.
- **Optional Startup Check** — Off by default for strict offline operation; can be toggled on in **Settings**.

### 🔍 Offline Heuristic Scanner
- **Masquerading Double Extensions** (`HEUR.DoubleExtension`) — Detects executables and scripts disguised with document or media extensions (e.g., `invoice.pdf.exe`, `photo.jpg.scr`).
- **Unicode RTLO Filename Spoofing** (`HEUR.RTLOFilename`) — Flags `U+202E` Right-to-Left Override characters used to disguise extensions.
- **Disguised Windows PE Binaries** (`HEUR.DisguisedPE`) — Inspects binary `MZ` / `PE\0\0` headers inside files carrying non-executable extensions (`.pdf`, `.jpg`, `.png`, `.txt`, `.docx`, etc.).
- **Shannon Byte Entropy Analysis** (`HEUR.HighEntropyPacked`) — Computes byte entropy (`0.00 – 8.00` bits/byte) on PE binaries to surface heavily packed or encrypted executables.
- **Persistence & Location Rules** (`HEUR.AutorunInf`, `HEUR.TempExecutable`, `HEUR.RansomNotePattern`) — Flags auto-launch `autorun.inf` directives, loose executables dropped in root `%TEMP%`, and ransomware note naming artifacts.
- **SHA-256 Signature & Allowlist Engine** (`SIG.KnownTestHash`, `SIG.CustomBlocklist`) — Matches files against inert SHA-256 hex digests without embedding any raw test malware payloads in source or compiled binaries.

### 📡 Real-time Folder Watcher
- Uses native Windows `FileSystemWatcher` to monitor high-risk directories (`Downloads`, `Desktop`, or custom folders) and automatically inspects newly created or renamed files in the background.

### ⚙️ Processes, Startup & Firewall Inspectors
- **Processes** — Lists active processes with PID, memory footprint, thread count, executable path, and path-based risk scoring, plus one-click executable scanning.
- **Startup** — Audits `HKCU\...\Run`, `HKCU\...\RunOnce`, `HKLM\...\Run`, and Windows Startup folders. Automatically saves a JSON backup before enabling or disabling current-user (`HKCU`) entries.
- **Firewall & Sockets** — Read-only inspection of Domain, Private, and Public Windows Firewall profiles alongside active local TCP connections and listening TCP/UDP ports.

### 🔒 Quarantine Vault & 🗑️ Secure Shredder
- **Quarantine Vault** — Moves isolated files into `%LOCALAPPDATA%\SentinelScan\Quarantine\` inside reversible byte-armored `.qvault` containers so quarantined files cannot be accidentally executed, verifying the original **SHA-256** digest upon restoration.
- **Secure Shredder** — Overwrites sensitive user files (`1-Pass Zero`, `3-Pass Standard`, or `7-Pass Thorough`) before unlinking, while blocking protected OS paths (`C:\Windows`, `Program Files`).

### 🎨 6 Themes & 3 Navigation Layouts
- **Themes** — Switch live between **Midnight** (default), **Carbon**, **Nord**, **Solar**, **Violet**, and **Daylight**.
- **Layouts** — Toggle between **Sidebar** (`Layout: sidebar`), **Compact** icon rail (`Layout: compact`), and **Topbar** (`Layout: topbar`) via the top-right layout button (`☰`) or Settings (`⚙`).

---

## 🚀 Getting Started (Build & Run on Windows)

SentinelScan is distributed as **clean, auditable C# source code** rather than pre-compiled unsigned `.exe` downloads. Building locally on your machine ensures full transparency and avoids Windows SmartScreen *"Mark of the Web"* (`Zone.Identifier`) prompts on downloaded executables.

### Prerequisites
- **Windows 10** (1809+) or **Windows 11**
- **[.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)** (or newer, including .NET 9 / .NET 10 SDK — `RollForward` is enabled)
  - *Optional:* **Visual Studio 2022+** with the *.NET desktop development* workload

### Option 1: Run with the .NET CLI
```powershell
git clone https://github.com/Makerxm800/SentinelScan.git
cd SentinelScan
dotnet run --project src/SentinelScan/SentinelScan.csproj -c Release
```

### Option 2: Build in Visual Studio
1. Open **`SentinelScan.sln`** in Visual Studio 2022 or newer.
2. Select **Release** (or **Debug**) configuration.
3. Press **F5** (or click **Start**) to build and launch SentinelScan.

### Building a Standalone Local Executable (Optional)
To build a local `.exe` on your own PC:
```powershell
dotnet publish src/SentinelScan/SentinelScan.csproj -c Release -r win-x64 --self-contained false -o ./artifacts
```
Your locally compiled executable will be placed in `./artifacts/SentinelScan.exe`.

---

## 📁 Project Structure

```text
SentinelScan/
├── SentinelScan.sln                     # Visual Studio Solution
├── README.md                            # Documentation
├── LICENSE                              # MIT License
└── src/
    └── SentinelScan/
        ├── SentinelScan.csproj          # .NET 8 Windows Forms project (zero external packages)
        ├── Program.cs                   # Application entry point (PerMonitorV2 High-DPI)
        ├── Models/                      # Strongly-typed domain & persistence models
        ├── Services/                    # Scanner, Quarantine, Watcher, Process, Startup, Firewall, Shredder
        ├── Themes/                      # Midnight, Carbon, Nord, Solar, Violet & Daylight palettes
        └── UI/
            ├── MainForm.cs              # Application shell, header, sidebar/topbar & status bar
            ├── Controls/                # Custom GDI+ vector icons, cards, buttons & themed grids
            └── Views/                   # All 11 feature views + Settings view
```

---

## 🔐 Privacy & Security Architecture

- **100% Offline** — Zero HTTP clients, zero cloud lookups, zero analytics, and zero background services after exit.
- **No Raw Malware Strings** — Detection signatures use cryptographic **SHA-256** hex digests and structural file heuristics (`MZ`/`PE` header offsets, byte entropy, extension analysis) so the repository and compiled binary never trigger false-positive antivirus warnings.
- **Local User Data** — Settings, quarantine containers, startup backups, definitions, and scan history are stored transparently under `%LOCALAPPDATA%\SentinelScan\`.

> **Disclaimer:** SentinelScan is an open-source heuristic scanner and system inspection utility. It does not install kernel-mode drivers and is designed to complement — not replace — your operating system's primary antivirus protection (such as Microsoft Defender).

---

## 📄 License

Released under the [MIT License](LICENSE).
