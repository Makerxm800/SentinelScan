# 🛡️ SentinelScan v6.5.0

**SentinelScan** is a modern, standalone desktop file, heuristic, multi-layer anti-malware, and live web/IP security suite for **Windows 10/11 (`.exe`)** and **macOS 12+ (`.app`)**.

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

## ✨ What's New in v6.5.0

### 1. Multi-Layer Malwarebytes-Style Protections (`Settings -> Advanced Shields` & Dashboard)
- **Ransomware Protection** — Detects extortion notes and recovery-inhibiting Shadow Copy / boot wipe scripts (`vssadmin`, `wbadmin`, `bcdedit`).
- **Brute Force Protection** — Detects rapid outbound connection bursts across RDP, SSH, SMB, and database ports.
- **Advanced Script & Fileless Protection** — Flags encoded PowerShell/WSH/shell stagers and living-off-the-land network cradles.
- **Exploit Protection & Protected Applications** — Monitors browsers, PDF readers, and office apps for anomalous outbound C2 socket activity.
- **Malware & PUP + Email Attachment Shield** — Scans `.eml`/`.msg` containers for embedded executable attachments and flags PUPs/miners.
- **Tamper Protection, Webcam Access Monitor & Play Mode** — Guards SentinelScan's process against termination, alerts on live webcam activation, and suppresses background popups during gaming or presentations.

### 2. Real In-App & Native OS Notifications
- Animated in-app toast cards paired with native Windows & macOS desktop notifications for Virus/Web Threats, Scan Completion, and Software Updates (configurable in **Settings -> Notifications** with 1-click test).

### 3. Smooth Inertial Scrolling, Animated Tab Indicators & Clean UI
- **Smooth Inertial Scrolling** across Dashboard, File Scanner, Real-Time Shield, Web Shield, Settings, and tables.
- **Animated Navigation Indicators** across Left Sidebar, Compact Rail, Top Tab Bar, and Bottom Floating Dock.
- **Streamlined Header & Non-Clipping Dashboard Cards** — Clean top bar without duplicate branding clutter and interactive Real-Time Protection Layer cards.

### 4. True In-App Automatic Self-Updater & Live Web Shield
- **In-App Self-Updater** — Checks GitHub Releases, verifies `SHA-256` integrity, downloads with a live progress bar, swaps the standalone binary, and restarts SentinelScan automatically.
- **Live Web & IP Shield** — Real-time outbound IP/domain monitor, live SSL/TLS certificate & phishing URL scanner, and active OS firewall & `hosts` blocking.

---

## 🔐 Privacy

- **Zero Telemetry** — 100% local file and socket inspection with zero cloud file uploads.
- **Local Data Folder** — `%LOCALAPPDATA%\SentinelScan` (Windows) or `~/Library/Application Support/SentinelScan` (macOS).

---

## 📄 License

Released under the [MIT License](LICENSE).
