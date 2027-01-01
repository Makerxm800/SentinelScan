# 🛡️ SentinelScan v6.6.0

**SentinelScan** is a modern, standalone desktop file, heuristic, multi-layer anti-malware, and live web/IP security suite for **Windows 10/11 (`.exe`)** and **macOS 12+ (`.app`)**.

Download the ready-to-run standalone app directly from **[GitHub Releases](https://github.com/Makerxm800/SentinelScan/releases/latest)** and launch it immediately — nothing else to install.

![SentinelScan dashboard](docs/images/hero.png)

---

## ⬇️ Download Ready-to-Run App

| Operating System | Architecture | Download Package | How to Run |
| :--- | :--- | :--- | :--- |
| **Windows 10 / 11** | x64 (Intel / AMD) | `SentinelScan-win-x64.exe` | Double-click `.exe` directly |
| **Windows 11** | ARM64 (Snapdragon) | `SentinelScan-win-arm64.exe` | Double-click `.exe` directly |
| **Windows (portable)** | x64 / ARM64 | `SentinelScan-win-x64-portable.zip` / `SentinelScan-win-arm64-portable.zip` | Unzip anywhere (USB works), run `SentinelScan.exe` — data stays in `SentinelScan-data` beside it |
| **macOS 12+** | Apple Silicon (M1–M4) | `SentinelScan-macos-arm64.zip` | Unzip and open `SentinelScan.app` |
| **macOS 12+** | Intel (x64) | `SentinelScan-macos-x64.zip` | Unzip and open `SentinelScan.app` |

> **macOS Gatekeeper Tip:** On first launch of an unsigned open-source `.app`, right-click `SentinelScan.app` -> **Open** (or run `xattr -cr SentinelScan.app`).
>
> **macOS portable:** put a `SentinelScan-data` folder beside `SentinelScan.app` and SentinelScan keeps everything in it instead of your profile. You can also switch portable mode on/off in **Settings -> Storage & Portable** on both platforms.

---

## ✨ What's New in v6.6.0

- **One clear navigation** — a single sidebar with icon + label and an animated selected indicator. The duplicate top bar / bottom dock / layout choices are gone; on a narrow window the same sidebar collapses to an icon rail by itself. A running scan keeps going across tab switches.
- **Much faster Quick and Deep scans** — bounded parallel inspection, single-pass file reads, hash-only-when-needed, throttled progress, and an unchanged-clean cache so repeat scans skip files that have not changed (findings are always re-inspected). On a 2,606-file / 515 MB synthetic corpus: cold Quick 66.6s/26.7s -> **6.6s**, cold Deep 12.0s/34.7s -> **3.4s**, warm repeat scans **~0.1s** — Detection was then tuned to strong/combined indicators only: on that same corpus, 217 high-entropy false positives and 1 name-only ransom-note flag are gone — **5 real-pattern threats** remain flagged, clean files stay clean.
- **Normal-size toggles, reworked buttons & UI** — every toggle is a normal 42×24 switch (one click = one toggle, keyboard friendly), buttons share one design system with hover/press/focus/disabled states, typed two-line X buttons (line-to-line animation, no circle/box), remade − □ × window controls, new settings gear icon, and repeated notices replace instead of stacking.
- **Exactly one update toggle** — **Settings -> Updates** is the only place: one "Check for updates on launch" switch and one Check for Updates button. The updater itself is unchanged: GitHub Releases, SHA-256 verification, silent install, restart.
- **Simple themes that work** — Device (follows your system) + Midnight, Carbon, Nord, Solar, Violet, Daylight. The themes themselves are the picker (compact swatch grid in Settings, exactly one selected) and every theme repaints the whole app — surfaces, borders, buttons, toggles, tabs, popups.
- **Portable mode** — `SentinelScan-data` beside the app holds settings, history, quarantine, scan cache, logs and update staging; your profile is never touched. Switching is merge-safe (never overwrites), takes effect on restart, is honest about read-only folders, and updates stay portable.
- **Info page** — everything about SentinelScan in one place: private by design, protection layers, where your data lives, honest limits, and only the latest what's new.
- **Settings make sense** — circular gear button opens organized sections: Appearance, Protection & Web, Advanced Shields, Scanning, Notifications, Storage & Portable, Updates.

![Dashboard](docs/images/01-dashboard.png)
![Quick scan results](docs/images/02-scan-quick-results.png)
![Running Processes](docs/images/14-processes.png)
![Settings — Appearance theme grid](docs/images/03-settings-appearance.png)
![Settings — Updates, one switch](docs/images/04-settings-updates.png)
![Settings — Storage & Portable](docs/images/05-settings-storage.png)
![Settings — About SentinelScan](docs/images/07-info.png)
![Daylight light theme](docs/images/08-daylight-dashboard.png)
![Violet theme](docs/images/09-violet-dashboard.png)
![Window controls and typed X, dark and light](docs/images/13-x-window-controls-closeup.png)

▶️ [Watch the 20-second showcase](docs/images/sentinelscan-showcase.mp4) — Quick scan, tab switches, Info, Settings -> Updates toggle.

---

## 🛡️ Protection Layers

- **Heuristic File Scanner** — executable-header verification (PE/Mach-O), disguised & double extensions, ransomware notes and shadow-copy wipe scripts, fileless script stagers, packed binaries staged in Temp (combined indicators — entropy alone never flags a file), script email attachments, custom SHA-256 allow/block lists.
- **Real-Time Folder Shield + Quarantine Vault** — watches Downloads/Desktop/watched folders, isolates critical threats into encrypted `.qvault` storage.
- **Live Web & IP Shield** — outbound connection monitoring, blocked hosts/IPs, website & SSL/TLS checks.
- **Advanced Shields** — ransomware, exploit, brute-force, tamper, email-attachment, webcam, protected-apps and play-mode protections.
- **Tools** — processes, startup items, firewall inspector, secure shredder, scan history, definitions.

SentinelScan works alongside your OS built-in protection (Microsoft Defender / XProtect) — it does not replace it. There is no cloud reputation service and no kernel driver, by design. Builds are not code-signed yet, so Windows/macOS may show a first-run warning.

---

## 🔐 Privacy

- **Zero Telemetry** — no data collection, no account, no tracking, no ads. Files are inspected on your device only; nothing is uploaded.
- **Local Data Folder** — `%LOCALAPPDATA%\SentinelScan` (Windows) or `~/Library/Application Support/SentinelScan` (macOS), or `SentinelScan-data` beside the app in portable mode.
- The only network calls are the ones you can see: update checks against GitHub Releases and the Web Shield monitoring you control.

---

## 📄 License

Released under the [MIT License](LICENSE).
