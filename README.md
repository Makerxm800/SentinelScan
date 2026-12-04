# 🛡️ SentinelScan v6.4.0

**SentinelScan** is a modern, standalone desktop file, heuristic, and live web/IP security suite for **Windows 10/11 (`.exe`)** and **macOS 12+ (`.app`)**.

Download the ready-to-run standalone app directly from **[GitHub Releases](https://github.com/Makerxm800/SentinelScan/releases/latest)** and launch it immediately — nothing else to install.

---

## ⬇️ Download Ready-to-Run App

| Operating System | Architecture | Download Package | How to Run |
| :--- | :--- | :--- | :--- |
| **Windows 10 / 11** | x64 (Intel / AMD) | `SentinelScan-win-x64.exe` | Double-click `.exe` directly |
| **Windows 11** | ARM64 (Snapdragon) | `SentinelScan-win-arm64.exe` | Double-click `.exe` directly |
| **macOS 12+** | Apple Silicon (M1–M4) | `SentinelScan-macos-arm64.zip` | Unzip and open `SentinelScan.app` |
| **macOS 12+** | Intel (x64) | `SentinelScan-macos-x64.zip` | Unzip and open `SentinelScan.app` |

> **macOS Gatekeeper Tip:** On first launch of an unsigned open-source `.app`, right-click `SentinelScan.app` -> **Open** (or run `xattr -cr SentinelScan.app`).

---

## ✨ What's New in v6.4.0

### 1. Live Web & IP Shield (`Web Shield`)
- **Live Outbound IP & Domain Monitor** — Tracks active external connections across browsers, apps, and scripts in real time with remote IP, port, resolved hostname, owning process, and threat verdict.
- **Website & IP Safety Scanner** — Inspect any URL, domain, or IP address for live DNS records, HTTPS/TLS X.509 certificate validity & expiration, cross-domain redirects, Punycode lookalike domains, and IP-logger tricks.
- **Active OS Blocking** — Block malicious IP addresses (Windows Firewall outbound block rule) and domains (OS `hosts` sinkhole) with 1-click unblock management.

### 2. True In-App Automatic Self-Updater
- Clicking **Updates** checks official GitHub Releases inside SentinelScan, verifies `SHA-256` integrity, downloads the new standalone binary with a live progress bar, replaces the installed app, and restarts automatically.

### 3. Unified Single-Window In-App Modals & Clean Header
- **In-App Overlay Modals** — Settings, Software Updates, and confirmation dialogs open smoothly *inside* SentinelScan itself — never spawning extra taskbar windows or duplicate OS titlebars.
- **Clean Header & Consolidated Settings** — Color Theme (`Midnight`, `Carbon`, `Nord`, `Solar`, `Violet`, `Daylight`) and Navigation Layout (`Left Sidebar`, `Compact Rail`, `Top Tab Bar`, `Bottom Dock`) live cleanly inside **Settings -> Theme & Layout**.
- **Anti-Misclick Safe Controls & Smart Scaling** — Press-and-drag-outside cancels clicks cleanly across every button, switch, tab, and row, paired with non-clipping responsive inspector panels.

### 4. File Scanner, Folder Shield, Quarantine & System Tools
- **3-Tab Scanned Files View** — Browse **All Scanned Files**, **Detected Risks**, and **Quarantined & Trusted** with full file paths and explicit file-handling status.
- **Real-Time Folder Shield & Quarantine Vault** — Monitors Downloads/Desktop with smart `.tmp`/`.sp0` cache-noise filtering and encrypted `.qvault` isolation.
- **Process, Startup, Firewall & Shredder Modules** — Inspect live processes, startup items, network sockets, and multi-pass file wiping.

---

## 🔐 Privacy

- **Zero Telemetry** — 100% local file and socket inspection with zero cloud file uploads.
- **Local Data Folder** — `%LOCALAPPDATA%\SentinelScan` (Windows) or `~/Library/Application Support/SentinelScan` (macOS).

---

## 📄 License

Released under the [MIT License](LICENSE).
