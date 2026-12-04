# 🛡️ SentinelScan v6.3.0

**SentinelScan** is a modern, standalone **Windows (`.exe`) & macOS (`.app`)** heuristic security scanner and system inspection suite built with **C# on .NET 10** and **Avalonia UI**.

No SDK or runtime installation is required — download the standalone Windows `.exe` or macOS `.app` bundle straight from **[GitHub Releases](https://github.com/Makerxm800/SentinelScan/releases/latest)** and launch it directly.

---

## ⬇️ Download Standalone App (No SDK Needed)

Grab the latest ready-to-run build for your platform from **[Releases (v6.3.0)](https://github.com/Makerxm800/SentinelScan/releases/tag/v6.3.0)**:

| Platform | Architecture | Download File | How to Run |
| :--- | :--- | :--- | :--- |
| **Windows 10 / 11** | x64 (Intel / AMD) | **`SentinelScan-win-x64.exe`** | Double-click `SentinelScan-win-x64.exe` (single-file executable with native `.ico` icon) |
| **Windows 11 ARM** | ARM64 | **`SentinelScan-win-arm64.exe`** | Double-click `SentinelScan-win-arm64.exe` |
| **macOS** | Apple Silicon (M1–M4) | **`SentinelScan-macos-arm64.zip`** | Unzip and open **`SentinelScan.app`** (includes native `.icns` bundle icon) |
| **macOS** | Intel (x64) | **`SentinelScan-macos-x64.zip`** | Unzip and open **`SentinelScan.app`** |

---

## ✨ What's New in v6.3.0

- **Real Native App Icons (`.ico` & `.icns`)** — Crisp multi-resolution Windows `.ico` (`16px`–`256px`) embedded into `.exe` plus macOS `.icns` (`128px`–`1024px`) inside `SentinelScan.app` and window titlebars.
- **Smooth GPU Animations** — Spring-eased button hover/press transitions, card lift micro-interactions, animated pill toggle switches, and smooth view/modal fade-slide transitions.
- **Modal Settings Popup & Meaningful Antivirus Toggles** — Settings opens as a sleek modal dialog (never replacing your active workspace) with 4 categorized sections and animated switches tied directly to real protection modules (*Real-Time Shield on Launch*, *Auto-Quarantine Critical Threats*, *Smart Cache/Temp Churn Filter*, *Deep PE/Mach-O Header Verification*, *Extension Masquerade Shield*, *Entropy Packer Analysis*).
- **Visual Menu Layout Picker** — Switch instantly via a visual flyout between **Left Sidebar**, **Compact Icon Rail**, **Top Tab Bar**, and **Bottom Floating Dock**.
- **Redesigned 3-Tab Scanned Files & Forensic Risk Inspector** — Browse **All Scanned Files**, **Detected Risks**, and **Quarantined & Trusted** items with file-type & risk icons, full file paths, explicit file-handling status (*what SentinelScan did with the file*), Shannon entropy meter bar, and SHA-256 copy/quarantine/trust actions.

---

## 🔍 Core Security Modules

### 1. Heuristic File & Risk Scanner (Windows PE + macOS Mach-O)
- **3-Tab Scanned Files Audit** — Inspect every verified clean file, flagged risk, and quarantined/trusted item side-by-side with a live forensic details panel.
- **Disguised Native Binaries (`HEUR.DisguisedPE`)** — Verifies raw `MZ`/`PE\0\0` and `Mach-O` headers inside files masquerading as `.pdf`, `.jpg`, `.png`, `.docx`, or `.txt`.
- **Double-Extension & RTLO Spoofing (`HEUR.DoubleExtension`, `HEUR.RTLOFilename`)** — Catches `invoice.pdf.exe` and hidden `U+202E` directional override spoofing.
- **Shannon Byte Entropy Analysis (`HEUR.HighEntropyPacked`)** — Calculates byte randomness (`0.00 – 8.00` bits/byte) to surface crypters and packed executables.
- **SHA-256 Signature & Allowlist Engine** — Pure cryptographic SHA-256 matching with custom blocklists and 1-click local hash allowlisting.

### 2. Real-time Folder Shield
- Monitors `Downloads`, `Desktop`, and custom protected directories via native OS file events, complete with inline **Skip Cache/Temp Noise** and **Auto-Quarantine Critical** switches plus a 3-tab live event inspector.

### 3. Processes, Startup & Firewall Inspectors
- **Processes** — Live process list with risk badges, PID, memory usage, thread count, and 1-click binary scanning.
- **Startup** — Audits Windows Registry `Run`/`RunOnce` & Startup folders and macOS `LaunchAgents`/`LaunchDaemons`, saving JSON backups before toggling user startup items.
- **Firewall & Network** — Read-only OS firewall status cards and active TCP/UDP socket table.

### 4. Quarantine Vault, Secure Shredder & Check for Updates
- **Quarantine Vault** — Isolates suspicious files inside reversible byte-armored `.qvault` containers with SHA-256 integrity verification on restore.
- **Secure Shredder** — Multi-pass (`1-Pass`, `3-Pass`, `7-Pass`) file overwrite & unlink while blocking OS system paths.
- **Check for Updates** — Queries GitHub Releases (`Makerxm800/SentinelScan`) and links directly to your OS & CPU build.

---

## 🛠️ Building from Source (Optional — For Developers)

Using the **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** on Windows or macOS:

```bash
git clone https://github.com/Makerxm800/SentinelScan.git
cd SentinelScan
dotnet run --project src/SentinelScan/SentinelScan.csproj -c Release
```

### Automated Standalone Packaging (`.github/workflows/dotnet-build.yml`)
- **Windows (`windows-latest`):** Publishes compressed self-contained single-file `.exe` binaries (`win-x64` & `win-arm64`) with embedded multi-resolution `SentinelScan.ico` resources.
- **macOS (`ubuntu-latest` zero-queue cross-build):** Cross-publishes `osx-arm64` & `osx-x64` `.NET 10` bundles, packages `SentinelScan.app` (`Info.plist` + `SentinelScan.icns`), and recursively ad-hoc signs each `.app` bundle via `rcodesign`.
- **GitHub Releases (`v*` tags):** Automatically generates `SHA256SUMS.txt` and attaches all 4 standalone desktop binaries to the tagged GitHub Release.

---

## 🔐 Privacy & Security Note

- **Zero Telemetry** — 100% offline file scanning with zero cloud file uploads or kernel drivers.
- **Local Storage** — Data is stored in `%LOCALAPPDATA%\SentinelScan` (Windows) or `~/Library/Application Support/SentinelScan` (macOS).

---

## 📄 License

Released under the [MIT License](LICENSE).
