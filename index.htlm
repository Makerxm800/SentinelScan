<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>SentinelScan — PC Security Toolkit</title>
<style>
  * { margin: 0; padding: 0; box-sizing: border-box; }
  :root {
    --bg: #0d1017;
    --surface: #151922;
    --surface2: #1c212c;
    --border: #2b3242;
    --fg: #e8ecf4;
    --muted: #8a93a8;
    --accent: #4c8dff;
    --ok: #3ecf8e;
    --warn: #f5a524;
    --danger: #f4525f;
    --critical: #ff3b5c;
  }
  body {
    font-family: 'Segoe UI', system-ui, -apple-system, sans-serif;
    background: var(--bg);
    color: var(--fg);
    line-height: 1.6;
    padding: 40px 24px;
    max-width: 1100px;
    margin: 0 auto;
  }
  .header {
    display: flex;
    align-items: center;
    gap: 16px;
    margin-bottom: 8px;
  }
  .shield {
    width: 48px; height: 48px;
    background: linear-gradient(135deg, var(--accent), #7c5cff);
    border-radius: 12px;
    display: flex; align-items: center; justify-content: center;
    font-size: 24px;
  }
  h1 { font-size: 28px; font-weight: 700; letter-spacing: -0.5px; }
  .tagline { color: var(--muted); font-size: 15px; margin-bottom: 32px; }
  .badge {
    display: inline-block;
    background: rgba(62, 207, 142, 0.12);
    color: var(--ok);
    border: 1px solid rgba(62, 207, 142, 0.3);
    border-radius: 6px;
    padding: 2px 10px;
    font-size: 12px;
    font-weight: 600;
    margin-left: 8px;
    vertical-align: middle;
  }
  h2 {
    font-size: 17px;
    font-weight: 600;
    margin: 32px 0 14px;
    padding-bottom: 8px;
    border-bottom: 1px solid var(--border);
    color: var(--fg);
  }
  .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 14px; }
  .card {
    background: var(--surface);
    border: 1px solid var(--border);
    border-radius: 12px;
    padding: 18px;
  }
  .card h3 {
    font-size: 14px;
    font-weight: 600;
    margin-bottom: 8px;
    display: flex;
    align-items: center;
    gap: 8px;
  }
  .card p { font-size: 13px; color: var(--muted); }
  .dot { width: 8px; height: 8px; border-radius: 50%; flex-shrink: 0; }
  .dot.ok { background: var(--ok); }
  .dot.warn { background: var(--warn); }
  .dot.danger { background: var(--danger); }
  .dot.accent { background: var(--accent); }
  pre {
    background: var(--surface2);
    border: 1px solid var(--border);
    border-radius: 8px;
    padding: 14px 16px;
    font-family: 'Cascadia Code', 'Consolas', monospace;
    font-size: 13px;
    overflow-x: auto;
    color: #c9d4e8;
    margin: 10px 0;
  }
  code {
    font-family: 'Cascadia Code', 'Consolas', monospace;
    font-size: 12.5px;
    background: var(--surface2);
    padding: 2px 6px;
    border-radius: 4px;
    color: #9ecbff;
  }
  ul { margin-left: 20px; font-size: 14px; }
  li { margin-bottom: 6px; color: #c4cde0; }
  .pill {
    display: inline-block;
    font-size: 11px;
    font-weight: 600;
    padding: 3px 9px;
    border-radius: 20px;
    margin-right: 6px;
  }
  .pill.crit { background: rgba(255,59,92,0.15); color: var(--critical); }
  .pill.high { background: rgba(244,82,95,0.15); color: var(--danger); }
  .pill.med { background: rgba(245,165,36,0.15); color: var(--warn); }
  .pill.low { background: rgba(138,147,168,0.15); color: var(--muted); }
  .footer {
    margin-top: 40px;
    padding-top: 20px;
    border-top: 1px solid var(--border);
    color: var(--muted);
    font-size: 12px;
    text-align: center;
  }
  .note {
    background: rgba(245, 165, 36, 0.08);
    border-left: 3px solid var(--warn);
    border-radius: 6px;
    padding: 12px 16px;
    font-size: 13px;
    color: #e0cfa8;
    margin: 14px 0;
  }
</style>
</head>
<body>

<div class="header">
  <div class="shield">🛡️</div>
  <div>
    <h1>SentinelScan <span class="badge">v1.0.0</span></h1>
  </div>
</div>
<p class="tagline">Open-source PC security toolkit — heuristic malware scanning, quarantine, and startup inspection. No network calls. No telemetry. 100% offline.</p>

<h2>What It Does</h2>
<div class="grid">
  <div class="card">
    <h3><span class="dot accent"></span>Heuristic Scanner</h3>
    <p>Detects double extensions, disguised executables, ransomware notes, suspicious scripts, and packed binaries using entropy analysis.</p>
  </div>
  <div class="card">
    <h3><span class="dot ok"></span>Quarantine Vault</h3>
    <p>Safely isolate suspicious files with SHA-256 verification. Restore or permanently delete with one click.</p>
  </div>
  <div class="card">
    <h3><span class="dot warn"></span>Startup Inspector</h3>
    <p>Audit registry Run keys and startup folders. Risk-scores each entry and backs up before disabling.</p>
  </div>
  <div class="card">
    <h3><span class="dot accent"></span>6 Pro Themes</h3>
    <p>Midnight, Carbon, Nord, Solar, Violet, and Daylight — switch instantly with a full UI restyle.</p>
  </div>
</div>

<h2>Detection Rules</h2>
<ul>
  <li><span class="pill crit">CRITICAL</span> EICAR test signature, blocklist hash match, ransomware note patterns</li>
  <li><span class="pill high">HIGH</span> Double extensions, RTL-override filename tricks, encoded PowerShell payloads</li>
  <li><span class="pill med">MEDIUM</span> Executables in temp folders, autorun.inf, persistence commands</li>
  <li><span class="pill low">LOW</span> High-entropy packed binaries, obfuscated script markers</li>
</ul>

<h2>Install & Run</h2>
<pre>git clone https://github.com/YOURNAME/sentinelscan.git
cd sentinelscan
python run.py</pre>

<div class="note">
  <strong>⚠️ Honest Disclaimer:</strong> SentinelScan is a heuristic scanner and inspection tool — it is <em>not</em> a replacement for Windows Defender, Malwarebytes, or any signature-based antivirus. It has no real-time protection and no cloud threat intelligence. Use it alongside a proper AV, not instead of one.
</div>

<h2>Project Structure</h2>
<pre>sentinelscan/
├── run.py                  # Launcher
├── sentinelscan/
│   ├── __init__.py
│   ├── theme.py            # 6 colour themes + ttk styling
│   ├── engine.py           # Scanner, quarantine, startup, reports
│   └── app.py              # Tkinter GUI
├── README.md
├── LICENSE
└── requirements.txt        # (empty — stdlib only)</pre>

<h2>Privacy</h2>
<ul>
  <li>Zero network requests — fully offline operation</li>
  <li>No analytics, no telemetry, no phone-home</li>
  <li>All data stays in <code>~/.sentinelscan/</code></li>
  <li>Source is fully auditable — read every line before you run it</li>
</ul>

<div class="footer">
  SentinelScan v1.0.0 · MIT License · Built with Python standard library only
</div>

</body>
</html>
