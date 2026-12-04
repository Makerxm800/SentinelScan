# 🛡️ SentinelScan v6.2.0

**SentinelScan** is a modern, standalone **Windows (`.exe`) & macOS (`.app`)** heuristic security scanner and system inspection suite built with **C# on .NET 10** and **Avalonia UI**.

No SDK or runtime installation is required — download the standalone Windows `.exe` or macOS `.app` bundle straight from **[GitHub Releases](https://github.com/Makerxm800/SentinelScan/releases/latest)** and launch it directly.

---

## ⬇️ Download Standalone App (No SDK Needed)

Grab the latest ready-to-run build for your platform from **[Releases](https://github.com/Makerxm800/SentinelScan/releases/latest)**:

| Platform | Architecture | Download File | How to Run |
| :--- | :--- | :--- | :--- |
| **Windows 10 / 11** | x64 (Intel / AMD) | **`SentinelScan-win-x64.exe`** | Double-click `SentinelScan-win-x64.exe` (single-file self-contained executable) |
| **Windows 11 ARM** | ARM64 | **`SentinelScan-win-arm64.exe`** | Double-click `SentinelScan-win-arm64.exe` |
| **macOS** | Apple Silicon (M1–M4) | **`SentinelScan-macos-arm64.zip`** | Unzip and open **`SentinelScan.app`** (or move to `/Applications`) |
| **macOS** | Intel (x64) | **`SentinelScan-macos-x64.zip`** | Unzip and open **`SentinelScan.app`** (or move to `/Applications`) |

---

## ✨ Features

### 📊 Dashboard
- **Live Security Metrics** — Color-accented status cards for *Files scanned*, *Findings*, *Critical* detections, and *Quarantined* items.
- **One-Click Scan Modes** — Launch **Quick Scan**, **Deep Scan**, or **Custom** folder scans directly from the home view.
- **Your Devices** — Displays mounted drives (`C:` on Windows, `Macintosh HD` & `/Volumes/*` on macOS) with real capacity bars, **Open**, and **Scan** actions.
- **Quick Shortcuts** — Instant access to **Real-time**, **Quarantine**, **Tools**, and **Check Updates**.

### 🔍 Offline Heuristic Engine (Windows PE + macOS Mach-O)
- **Masquerading Double Extensions** (`HEUR.DoubleExtension`) — Catches executables/scripts disguised with bait document or media extensions (e.g., `invoice.pdf.exe`, `report.pdf.command`).
- **Unicode RTLO Filename Spoofing** (`HEUR.RTLOFilename`) — Flags `U+202E` directional override filename spoofing.
- **Disguised Native Binaries** (`HEUR.DisguisedPE`) — Inspects binary `MZ`/`PE\0\0` (Windows) and `Mach-O` (macOS) headers inside files carrying document or image extensions (`.pdf`, `.jpg`, `.png`, `.txt`, `.docx`, etc.).
- **Shannon Byte Entropy Analysis** (`HEUR.HighEntropyPacked`) — Computes byte entropy (`0.00 – 8.00` bits/byte) to surface heavily packed or encrypted binaries.
- **Persistence & Location Rules** (`HEUR.AutorunInf`, `HEUR.TempExecutable`, `HEUR.RansomNotePattern`) — Flags auto-launch directives, loose executables in root temp folders, and ransom-note artifacts.
- **SHA-256 Signature & Allowlist Engine** (`SIG.KnownTestHash`, `SIG.CustomBlocklist`) — Uses pure cryptographic SHA-256 hex digests without embedding raw malware test strings.

### 📡 Real-time Folder Watcher
- Monitors `Downloads`, `Desktop`, and custom folders using native OS file events (`ReadDirectoryChangesW` on Windows, `FSEvents` on macOS) and automatically inspects newly written files.

### ⚙️ Processes, Startup & Firewall Inspectors
- **Processes** — Live process list with PID, memory footprint, thread count, path-based risk scoring, and one-click binary scanning.
- **Startup** — Audits Registry `Run`/`RunOnce` & Startup folders on Windows, and `LaunchAgents`/`LaunchDaemons` `.plist` items on macOS, creating automatic JSON backups before toggling user startup entries.
- **Firewall & Sockets** — Read-only inspection of Windows Firewall profiles / macOS Application Firewall status alongside active local TCP/UDP sockets and listening ports.

### 🔒 Quarantine Vault, 🗑️ Secure Shredder & 🔄 Check for Updates
- **Quarantine Vault** — Isolates flagged files inside reversible byte-armored `.qvault` containers and verifies the original **SHA-256** hash upon restoration.
- **Secure Shredder** — Overwrites sensitive files (`1-Pass`, `3-Pass`, or `7-Pass`) before unlinking while protecting OS system directories.
- **Built-in Check for Updates** — Queries GitHub Releases (`api.github.com/repos/Makerxm800/SentinelScan/releases/latest`) and links directly to your platform's latest `.exe` or `.app.zip`.
- **6 Modern Themes & 3 Layouts** — Switch live between *Midnight*, *Carbon*, *Nord*, *Solar*, *Violet*, and *Daylight* themes, and *Sidebar*, *Compact*, or *Topbar* layouts.

---

## 🛠️ Building from Source (Optional — For Developers)

If you want to compile from source yourself using the **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** on Windows or macOS:

```bash
git clone https://github.com/Makerxm800/SentinelScan.git
cd SentinelScan
dotnet run --project src/SentinelScan/SentinelScan.csproj -c Release
```

To publish a standalone single-file Windows `.exe`:
```powershell
dotnet publish src/SentinelScan/SentinelScan.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
```

---

## 🔐 Privacy & Security Note

- **Zero Telemetry** — No analytics, no background cloud uploads, and no kernel drivers. Network access is only used when you check GitHub Releases for updates.
- **Local Storage** — Configuration, quarantine vault, scan history, and startup backups live transparently in `%LOCALAPPDATA%\SentinelScan` (Windows) or `~/Library/Application Support/SentinelScan` (macOS).
- **Companion Security Utility** — SentinelScan is an open-source heuristic scanner and system inspector designed to complement your operating system's primary protection (Microsoft Defender on Windows / XProtect on macOS).

---

## 📄 License

Released under the [MIT License](LICENSE).
