using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class WebProtectionService : IDisposable
    {
        private static readonly HashSet<int> HighRiskPorts = new HashSet<int>
        {
            23, 135, 139, 445, 1337, 3333, 4443, 4444, 5555, 6666, 6667, 6697, 8333, 9001, 9050, 14444, 31337
        };

        private static readonly HashSet<int> BruteForceRemoteAdminPorts = new HashSet<int>
        {
            21, 22, 23, 445, 1433, 3306, 3389, 5432, 5900, 5985, 5986
        };

        private static readonly HashSet<string> ScriptAndLotlBinaries = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "powershell", "pwsh", "cmd", "wscript", "cscript", "mshta",
            "rundll32", "regsvr32", "certutil", "bitsadmin", "msiexec", "bash", "sh", "osascript"
        };

        private static readonly string[] KnownIpGrabberDomains =
        {
            "grabify.link", "iplogger.org", "iplogger.com", "2no.co", "yip.su",
            "iplis.ru", "02ip.ru", "ezstat.ru", "ps3cfw.com"
        };

        private readonly AppDataStore _store;
        private readonly NotificationService? _notifications;
        private readonly ConcurrentDictionary<string, string> _ipToDomainCache = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, byte> _pendingReverseDns = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<int, (string Name, string Path, DateTime CachedUtc)> _pidCache = new ConcurrentDictionary<int, (string, string, DateTime)>();

        private Timer? _monitorTimer;
        private DateTime _lastDnsCacheSyncUtc = DateTime.MinValue;
        private DateTime _lastWebcamCheckUtc = DateTime.MinValue;
        private int _refreshBusy;
        private List<WebConnectionEntry> _latestConnections = new List<WebConnectionEntry>();

        public bool IsMonitoring { get; private set; }
        public int ActiveConnectionsCount => _latestConnections.Count;
        public int SuspiciousConnectionsCount => _latestConnections.Count(c => c.RiskLevel >= WebRiskLevel.Suspicious);

        public event EventHandler<IReadOnlyList<WebConnectionEntry>>? ConnectionsUpdated;
        public event EventHandler<WebConnectionEntry>? ThreatConnectionDetected;
        public event EventHandler<string>? SecurityAlertRaised;

        private readonly HashSet<string> _alertedSessionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _alertedWebcamApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public WebProtectionService(AppDataStore store, NotificationService? notifications = null)
        {
            _store = store;
            _notifications = notifications;
        }

        public void StartMonitoring()
        {
            if (IsMonitoring) return;
            IsMonitoring = true;
            _monitorTimer = new Timer(_ => _ = RefreshConnectionsInternalAsync(), null, TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(3000));
        }

        public void StopMonitoring()
        {
            IsMonitoring = false;
            _monitorTimer?.Dispose();
            _monitorTimer = null;
        }

        public IReadOnlyList<WebConnectionEntry> GetCurrentConnections() => _latestConnections;

        public async Task<IReadOnlyList<WebConnectionEntry>> RefreshNowAsync()
        {
            await RefreshConnectionsInternalAsync().ConfigureAwait(false);
            return _latestConnections;
        }

        private async Task RefreshConnectionsInternalAsync()
        {
            if (Interlocked.Exchange(ref _refreshBusy, 1) == 1)
            {
                return;
            }

            try
            {
                if (OperatingSystem.IsWindows() && (DateTime.UtcNow - _lastDnsCacheSyncUtc).TotalSeconds >= 12)
                {
                    _lastDnsCacheSyncUtc = DateTime.UtcNow;
                    SyncWindowsDnsCache();
                }

                if (_store.Settings.ProtectionWebcamMonitoring && (DateTime.UtcNow - _lastWebcamCheckUtc).TotalSeconds >= 8)
                {
                    _lastWebcamCheckUtc = DateTime.UtcNow;
                    InspectActiveWebcamAccess();
                }

                List<WebConnectionEntry> snapshot = await Task.Run(CollectActiveOutboundConnections).ConfigureAwait(false);
                _latestConnections = snapshot;
                ConnectionsUpdated?.Invoke(this, snapshot);

                // Brute Force Protection: detect anomalous burst of SYN_SENT / remote admin connections from single process
                if (_store.Settings.ProtectionBruteForce)
                {
                    var bruteGroups = snapshot
                        .Where(c => BruteForceRemoteAdminPorts.Contains(c.RemotePort))
                        .GroupBy(c => c.Pid)
                        .Where(g => g.Select(x => x.RemoteIp).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 5);

                    foreach (var bg in bruteGroups)
                    {
                        WebConnectionEntry sample = bg.First();
                        string bfKey = $"BF|{sample.Pid}|{sample.RemotePort}";
                        bool shouldAlert;
                        lock (_alertedSessionKeys)
                        {
                            shouldAlert = _alertedSessionKeys.Add(bfKey);
                        }
                        if (shouldAlert)
                        {
                            string msg = $"Brute Force Shield: '{sample.ProcessName}' (PID {sample.Pid}) opened rapid connections across multiple hosts on port :{sample.RemotePort}.";
                            SecurityAlertRaised?.Invoke(this, msg);
                            _notifications?.Notify("Brute Force Activity Detected", msg, NotificationCategory.VirusThreat, NotificationTone.Danger);
                        }
                    }
                }

                foreach (WebConnectionEntry entry in snapshot)
                {
                    if (entry.RiskLevel >= WebRiskLevel.Suspicious)
                    {
                        string key = $"{entry.Pid}|{entry.RemoteIp}:{entry.RemotePort}";
                        bool firstAlert;
                        lock (_alertedSessionKeys)
                        {
                            firstAlert = _alertedSessionKeys.Add(key);
                        }
                        if (firstAlert)
                        {
                            ThreatConnectionDetected?.Invoke(this, entry);
                            _notifications?.Notify(
                                "Web & IP Shield Alert",
                                $"{entry.ProcessName} connected to suspicious endpoint {entry.RemoteIp}:{entry.RemotePort} ({entry.VerdictLabel}).",
                                NotificationCategory.VirusThreat,
                                NotificationTone.Warning);
                        }
                    }
                }
            }
            catch
            {
                // Ignore transient socket table race conditions
            }
            finally
            {
                Interlocked.Exchange(ref _refreshBusy, 0);
            }
        }

        private List<WebConnectionEntry> CollectActiveOutboundConnections()
        {
            List<RawSocketRow> rawRows = OperatingSystem.IsWindows()
                ? ReadWindowsExtendedTcpTable()
                : ReadMacOsLsofTcpConnections();

            var results = new List<WebConnectionEntry>(rawRows.Count);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (RawSocketRow row in rawRows)
            {
                if (string.IsNullOrWhiteSpace(row.RemoteIp) || IsLoopbackOrUnspecified(row.RemoteIp) || row.RemotePort <= 0)
                {
                    continue;
                }

                string dedupKey = $"{row.Pid}|{row.RemoteIp}:{row.RemotePort}|{row.State}";
                if (!seen.Add(dedupKey))
                {
                    continue;
                }

                (string procName, string procPath) = ResolveProcessInfo(row.Pid, row.FallbackProcName);

                string domain = ResolveDomainOrQueueReverseDns(row.RemoteIp);
                string protocol = GuessProtocolLabel(row.RemotePort);

                var entry = new WebConnectionEntry
                {
                    Id = dedupKey,
                    Pid = row.Pid,
                    ProcessName = procName,
                    ProcessPath = procPath,
                    Protocol = protocol,
                    LocalEndpoint = row.LocalEndpoint,
                    RemoteIp = row.RemoteIp,
                    RemotePort = row.RemotePort,
                    Domain = domain,
                    State = row.State,
                    FirstSeenLocal = DateTime.Now
                };

                EvaluateConnectionRisk(entry);
                results.Add(entry);
            }

            return results
                .OrderByDescending(c => c.RiskScore)
                .ThenBy(c => c.ProcessName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.RemotePort)
                .ToList();
        }

        private void EvaluateConnectionRisk(WebConnectionEntry entry)
        {
            string hostLower = (entry.Domain ?? string.Empty).Trim().ToLowerInvariant();
            string ipLower = entry.RemoteIp.Trim().ToLowerInvariant();

            // Allowlist check
            if (_store.Settings.TrustedWebTargets.Any(t =>
                string.Equals(t, ipLower, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(hostLower) && (string.Equals(t, hostLower, StringComparison.OrdinalIgnoreCase) || hostLower.EndsWith("." + t.ToLowerInvariant(), StringComparison.Ordinal)))))
            {
                entry.RiskLevel = WebRiskLevel.Safe;
                entry.RiskScore = 0;
                entry.VerdictLabel = "Trusted Endpoint";
                entry.Reason = "Explicitly trusted in your SentinelScan Web Shield allowlist.";
                return;
            }

            // Blocklist check
            BlockedWebTarget? blockedHit = _store.Settings.BlockedWebTargets.FirstOrDefault(b =>
                string.Equals(b.Target, ipLower, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(hostLower) && (string.Equals(b.Target, hostLower, StringComparison.OrdinalIgnoreCase) || hostLower.EndsWith("." + b.Target.ToLowerInvariant(), StringComparison.Ordinal))));

            if (blockedHit != null)
            {
                entry.RiskLevel = WebRiskLevel.Blocked;
                entry.RiskScore = 96;
                entry.VerdictLabel = "Blocked Threat";
                entry.Reason = $"Matches blocked {blockedHit.TargetType} ({blockedHit.Target}) — {blockedHit.Reason}.";
                return;
            }

            int score = 0;
            var reasons = new List<string>();

            // 1. Known IP-grabber / tracking domains
            if (!string.IsNullOrEmpty(hostLower) && KnownIpGrabberDomains.Any(d => hostLower == d || hostLower.EndsWith("." + d, StringComparison.Ordinal)))
            {
                score += 85;
                reasons.Add("Known IP-grabber / tracking domain");
            }

            // 2. High-risk C2 / exploit / RAT / mining ports
            if (HighRiskPorts.Contains(entry.RemotePort))
            {
                score += 80;
                reasons.Add($"High-risk port :{entry.RemotePort} commonly associated with C2, remote shells, or miners");
            }

            // 3. Script / living-off-the-land process making external web connections
            string cleanProc = Path.GetFileNameWithoutExtension(entry.ProcessName);
            if (_store.Settings.ProtectionAdvancedScriptAndFileless && ScriptAndLotlBinaries.Contains(cleanProc))
            {
                score += 72;
                reasons.Add($"Command/script interpreter ({entry.ProcessName}) maintaining active external connection");
            }

            // 3b. Exploit Shield: Protected application communicating with unusual high/raw C2 port
            if (_store.Settings.ProtectionExploit &&
                _store.Settings.ProtectionConfigureProtectedApplications &&
                _store.Settings.ProtectedApplications.Any(a => string.Equals(a, cleanProc, StringComparison.OrdinalIgnoreCase)) &&
                HighRiskPorts.Contains(entry.RemotePort))
            {
                score += 85;
                reasons.Add($"Protected application ({entry.ProcessName}) communicating over exploit/C2 port :{entry.RemotePort}");
            }

            // 4. Executable running directly out of Temp / Downloads making outbound traffic
            if (!string.IsNullOrEmpty(entry.ProcessPath))
            {
                string pLower = entry.ProcessPath.ToLowerInvariant();
                if (pLower.Contains("\\appdata\\local\\temp\\") || pLower.Contains("/tmp/") || pLower.Contains("\\downloads\\"))
                {
                    score += 65;
                    reasons.Add("Process running from temporary/Downloads directory is communicating externally");
                }
            }

            // 5. Punycode IDN lookalike domain
            if (!string.IsNullOrEmpty(hostLower) && hostLower.Contains("xn--", StringComparison.Ordinal))
            {
                score += 55;
                reasons.Add("Punycode (xn--) internationalized domain — verify against homograph phishing");
            }

            // 6. Plaintext unencrypted HTTP
            if (entry.RemotePort == 80 || entry.RemotePort == 8080)
            {
                score += 32;
                reasons.Add($"Unencrypted HTTP traffic on port :{entry.RemotePort}");
            }

            // 7. Direct raw public IP on non-standard port with no reverse DNS
            if (string.IsNullOrEmpty(hostLower) && entry.RemotePort != 443 && entry.RemotePort != 80 && !IsPrivateOrLinkLocalIp(entry.RemoteIp))
            {
                score += 28;
                reasons.Add($"Direct raw IP connection on port :{entry.RemotePort} without hostname record");
            }

            score = Math.Clamp(score, 0, 100);
            entry.RiskScore = score;

            if (score >= 70)
            {
                entry.RiskLevel = WebRiskLevel.Suspicious;
                entry.VerdictLabel = "Suspicious Activity";
                entry.Reason = string.Join("; ", reasons) + ".";
            }
            else if (score >= 28)
            {
                entry.RiskLevel = WebRiskLevel.Caution;
                entry.VerdictLabel = entry.RemotePort == 80 ? "Unencrypted HTTP" : "Review Endpoint";
                entry.Reason = string.Join("; ", reasons) + ".";
            }
            else
            {
                entry.RiskLevel = WebRiskLevel.Safe;
                entry.VerdictLabel = entry.RemotePort == 443 ? "Encrypted HTTPS" : "Normal Traffic";
                entry.Reason = entry.RemotePort == 443
                    ? "Standard encrypted TLS/HTTPS session from a regular application."
                    : "Standard outbound TCP network session.";
            }
        }

        /// <summary>
        /// Performs a real live security, phishing, DNS, HTTP redirect, and TLS X.509 certificate inspection
        /// on any user-entered website URL, domain name, or IP address.
        /// </summary>
        public async Task<SiteCheckReport> AnalyzeSiteOrIpAsync(string rawInput, CancellationToken ct = default)
        {
            var report = new SiteCheckReport
            {
                InputTarget = (rawInput ?? string.Empty).Trim()
            };

            if (string.IsNullOrWhiteSpace(report.InputTarget))
            {
                report.RiskLevel = WebRiskLevel.Caution;
                report.VerdictTitle = "Enter a URL, Domain, or IP";
                report.Summary = "Type any website URL (e.g. https://github.com) or IP address to inspect its DNS, TLS certificate, redirects, and phishing indicators.";
                return report;
            }

            int score = 0;
            string candidate = report.InputTarget;

            // Check deceptive @ credential spoofing before Uri normalization
            if (candidate.Contains('@'))
            {
                score += 80;
                report.Flags.Add("Deceptive '@' credential prefix in URL — classic phishing trick hiding the true destination host.");
            }

            if (!candidate.Contains("://", StringComparison.Ordinal))
            {
                candidate = "https://" + candidate;
            }

            if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) || string.IsNullOrWhiteSpace(uri.Host))
            {
                report.RiskLevel = WebRiskLevel.Caution;
                report.VerdictTitle = "Invalid Address Format";
                report.Summary = "Could not parse a valid domain name or IP address from the input.";
                return report;
            }

            string host = uri.IdnHost.Trim().ToLowerInvariant();
            report.NormalizedHost = host;
            report.CheckedUrl = uri.ToString();
            report.IsHttps = string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);

            if (!report.IsHttps)
            {
                score += 35;
                report.Flags.Add("Uses unencrypted HTTP instead of HTTPS — traffic can be intercepted on public Wi-Fi.");
            }

            if (host.Contains("xn--", StringComparison.Ordinal) || uri.Host != uri.IdnHost)
            {
                score += 55;
                report.Flags.Add($"Internationalized Punycode domain ({host}) — check carefully for lookalike phishing letters.");
            }

            if (KnownIpGrabberDomains.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal)))
            {
                score += 88;
                report.Flags.Add("Matches a known IP-grabber / covert tracking link service.");
            }

            if (_store.Settings.BlockedWebTargets.Any(b => string.Equals(b.Target, host, StringComparison.OrdinalIgnoreCase)))
            {
                score += 92;
                report.Flags.Add("Currently listed in your SentinelScan Blocked Sites & IPs list.");
            }

            bool isRawIp = IPAddress.TryParse(host, out IPAddress? parsedIp);
            if (isRawIp)
            {
                score += 38;
                report.Flags.Add("Direct raw IP URL without a domain name — common in malware droppers and phishing pages.");
                if (parsedIp != null)
                {
                    report.ResolvedIps.Add(parsedIp.ToString());
                }
            }

            if (uri.Port != 80 && uri.Port != 443 && !uri.IsDefaultPort)
            {
                if (HighRiskPorts.Contains(uri.Port))
                {
                    score += 75;
                    report.Flags.Add($"Uses high-risk C2/exploit port :{uri.Port}.");
                }
                else
                {
                    score += 25;
                    report.Flags.Add($"Uses non-standard web port :{uri.Port}.");
                }
            }

            // 1. Live DNS Resolution
            if (!isRawIp)
            {
                try
                {
                    using var dnsCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    dnsCts.CancelAfter(TimeSpan.FromSeconds(4));
                    IPAddress[] addrs = await Dns.GetHostAddressesAsync(host, dnsCts.Token).ConfigureAwait(false);
                    foreach (IPAddress ip in addrs.Take(6))
                    {
                        report.ResolvedIps.Add(ip.ToString());
                        if (_store.Settings.BlockedWebTargets.Any(b => string.Equals(b.Target, ip.ToString(), StringComparison.OrdinalIgnoreCase)))
                        {
                            score += 90;
                            report.Flags.Add($"Resolves to blocked IP address {ip}.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    score += 25;
                    report.Flags.Add($"DNS lookup failed ({ex.GetBaseException().Message}). Domain may be offline, sinkholed, or unregistered.");
                }
            }

            // 2. Live TLS X.509 Certificate Handshake (Port 443 or custom HTTPS port)
            if (report.ResolvedIps.Count > 0)
            {
                int tlsPort = report.IsHttps ? (uri.IsDefaultPort ? 443 : uri.Port) : 443;
                await InspectTlsCertificateAsync(host, tlsPort, report, ct).ConfigureAwait(false);
                if (!report.CertificateValid && report.IsHttps)
                {
                    score += 55;
                }
            }

            // 3. Safe Non-Following HTTP HEAD Check (inspect status & redirect target without downloading page body)
            if (report.ResolvedIps.Count > 0)
            {
                await InspectHttpHeadRedirectAsync(uri, report, ct).ConfigureAwait(false);
            }

            score = Math.Clamp(score, 0, 100);
            report.RiskScore = score;

            if (score >= 70)
            {
                report.RiskLevel = WebRiskLevel.Suspicious;
                report.VerdictTitle = "Dangerous / High-Risk Endpoint";
                report.Summary = "Multiple security warnings were detected on this target. Avoid entering credentials or downloading files from this host.";
            }
            else if (score >= 30)
            {
                report.RiskLevel = WebRiskLevel.Caution;
                report.VerdictTitle = "Caution — Review Warnings";
                report.Summary = "This target exhibits unusual network, certificate, or URL characteristics worth verifying before proceeding.";
            }
            else
            {
                report.RiskLevel = WebRiskLevel.Safe;
                report.VerdictTitle = "Verified Safe Endpoint";
                report.Summary = "Valid DNS resolution, trusted HTTPS/TLS certificate, and zero phishing or spoofing indicators.";
                if (report.Flags.Count == 0)
                {
                    report.Flags.Add("Valid X.509 TLS certificate chain and matching hostname.");
                    report.Flags.Add("No Punycode homographs, deceptive redirects, or blocklist matches.");
                }
            }

            return report;
        }

        private static async Task InspectTlsCertificateAsync(string host, int port, SiteCheckReport report, CancellationToken ct)
        {
            try
            {
                using var tlsCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                tlsCts.CancelAfter(TimeSpan.FromSeconds(4.5));

                using var tcp = new TcpClient();
                await tcp.ConnectAsync(host, port, tlsCts.Token).ConfigureAwait(false);

                SslPolicyErrors observedErrors = SslPolicyErrors.None;
                X509Certificate2? certCopy = null;

                using var ssl = new SslStream(tcp.GetStream(), false, (_, cert, _, errors) =>
                {
                    observedErrors = errors;
                    if (cert != null)
                    {
                        certCopy = new X509Certificate2(cert);
                    }
                    return true;
                });

                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
                {
                    TargetHost = host
                }, tlsCts.Token).ConfigureAwait(false);

                if (certCopy != null)
                {
                    using (certCopy)
                    {
                        report.CertificateSubject = certCopy.GetNameInfo(X509NameType.SimpleName, false);
                        report.CertificateIssuer = certCopy.GetNameInfo(X509NameType.SimpleName, true);
                        report.CertificateExpiresLocal = certCopy.NotAfter.ToLocalTime();
                        report.CertificateValid = observedErrors == SslPolicyErrors.None && certCopy.NotAfter.ToUniversalTime() > DateTime.UtcNow;

                        if (certCopy.NotAfter.ToUniversalTime() <= DateTime.UtcNow)
                        {
                            report.Flags.Add($"Expired SSL/TLS certificate (expired {certCopy.NotAfter:yyyy-MM-dd}).");
                        }
                        else if (observedErrors != SslPolicyErrors.None)
                        {
                            report.Flags.Add($"Untrusted or mismatched SSL/TLS certificate ({observedErrors}).");
                        }
                    }
                }
            }
            catch
            {
                if (report.IsHttps)
                {
                    report.Flags.Add("Could not complete HTTPS/TLS handshake on port 443.");
                }
            }
        }

        private static async Task InspectHttpHeadRedirectAsync(Uri uri, SiteCheckReport report, CancellationToken ct)
        {
            try
            {
                using var handler = new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    ServerCertificateCustomValidationCallback = (_, _, _, _) => true
                };
                using var client = new HttpClient(handler)
                {
                    Timeout = TimeSpan.FromSeconds(4.5)
                };
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"SentinelScan-WebShield/{UpdateCheckerService.CurrentVersionString}");

                using var req = new HttpRequestMessage(HttpMethod.Head, uri);
                using HttpResponseMessage res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

                report.HttpStatusCode = (int)res.StatusCode;
                if (res.Headers.Location != null)
                {
                    string loc = res.Headers.Location.IsAbsoluteUri
                        ? res.Headers.Location.ToString()
                        : new Uri(uri, res.Headers.Location).ToString();

                    report.RedirectTarget = loc;
                    if (Uri.TryCreate(loc, UriKind.Absolute, out Uri? redirUri) &&
                        !string.Equals(redirUri.Host, uri.Host, StringComparison.OrdinalIgnoreCase) &&
                        !redirUri.Host.EndsWith("." + uri.Host, StringComparison.OrdinalIgnoreCase) &&
                        !uri.Host.EndsWith("." + redirUri.Host, StringComparison.OrdinalIgnoreCase))
                    {
                        report.Flags.Add($"Cross-domain HTTP redirect detected -> {redirUri.Host}");
                    }
                }
            }
            catch
            {
                // Non-fatal if host rejects HEAD or closes socket
            }
        }

        /// <summary>
        /// Adds a domain or IP address to SentinelScan's blocklist and enforces an OS-level block
        /// (Windows Firewall outbound IP block rule or OS hosts sinkhole entry, requesting UAC if needed).
        /// </summary>
        public async Task<(bool Saved, bool EnforcedInOs, string Message)> BlockTargetAsync(string rawTarget, string reason)
        {
            string cleaned = NormalizeBlockTarget(rawTarget, out bool isIp);
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                return (false, false, "Enter a valid public IP address or domain name to block.");
            }

            if (isIp && IsLoopbackOrUnspecified(cleaned))
            {
                return (false, false, "Cannot block localhost / loopback addresses.");
            }

            if (string.Equals(cleaned, "github.com", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cleaned, "api.github.com", StringComparison.OrdinalIgnoreCase))
            {
                return (false, false, "Blocking GitHub would disable SentinelScan software updates.");
            }

            bool enforced = await TryApplyOsBlockAsync(cleaned, isIp, unblock: false).ConfigureAwait(false);

            BlockedWebTarget? existing = _store.Settings.BlockedWebTargets
                .FirstOrDefault(b => string.Equals(b.Target, cleaned, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                _store.Settings.BlockedWebTargets.Insert(0, new BlockedWebTarget
                {
                    Target = cleaned,
                    TargetType = isIp ? "IP" : "Domain",
                    Reason = string.IsNullOrWhiteSpace(reason) ? "Blocked in Web Shield" : reason,
                    EnforcedInOs = enforced,
                    AddedUtc = DateTime.UtcNow
                });
            }
            else
            {
                existing.EnforcedInOs = enforced || existing.EnforcedInOs;
            }

            _store.SaveSettings();
            await RefreshConnectionsInternalAsync().ConfigureAwait(false);

            string msg = enforced
                ? $"Blocked {cleaned} in SentinelScan and active OS network protection."
                : $"Added {cleaned} to SentinelScan Web Shield alerts (accept Administrator prompt to enforce system-wide OS blocking).";

            return (true, enforced, msg);
        }

        public async Task<(bool Removed, string Message)> UnblockTargetAsync(string target)
        {
            string cleaned = NormalizeBlockTarget(target, out bool isIp);
            BlockedWebTarget? existing = _store.Settings.BlockedWebTargets
                .FirstOrDefault(b => string.Equals(b.Target, cleaned, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                return (false, "Target was not found in the blocklist.");
            }

            if (existing.EnforcedInOs)
            {
                await TryApplyOsBlockAsync(cleaned, isIp, unblock: true).ConfigureAwait(false);
            }

            _store.Settings.BlockedWebTargets.Remove(existing);
            _store.SaveSettings();
            await RefreshConnectionsInternalAsync().ConfigureAwait(false);

            return (true, $"Unblocked {cleaned}.");
        }

        private static string NormalizeBlockTarget(string raw, out bool isIp)
        {
            isIp = false;
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

            string trimmed = raw.Trim();
            if (trimmed.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? u))
            {
                trimmed = u.IdnHost;
            }
            else
            {
                int slash = trimmed.IndexOf('/');
                if (slash > 0) trimmed = trimmed.Substring(0, slash);
            }

            if (IPAddress.TryParse(trimmed, out IPAddress? ip))
            {
                isIp = true;
                return ip.ToString();
            }

            trimmed = trimmed.Trim('.').ToLowerInvariant();
            if (trimmed.Length < 3 || !trimmed.Contains('.') || trimmed.Any(ch => !(char.IsLetterOrDigit(ch) || ch == '.' || ch == '-')))
            {
                return string.Empty;
            }

            return trimmed;
        }

        private static Task<bool> TryApplyOsBlockAsync(string cleanTarget, bool isIp, bool unblock)
        {
            return Task.Run(() =>
            {
                try
                {
                    if (OperatingSystem.IsWindows())
                    {
                        bool isAdmin = IsWindowsAdministrator();
                        if (isIp)
                        {
                            string ruleName = $"SentinelScan_Block_{cleanTarget.Replace(':', '_')}";
                            string netshArgs = unblock
                                ? $"advfirewall firewall delete rule name=\"{ruleName}\""
                                : $"advfirewall firewall add rule name=\"{ruleName}\" dir=out action=block remoteip={cleanTarget}";

                            return RunWindowsNetOrHostsCommand("netsh.exe", netshArgs, requireElevation: !isAdmin);
                        }
                        else
                        {
                            string hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");
                            if (isAdmin)
                            {
                                ModifyHostsFileDirectly(hostsPath, cleanTarget, unblock);
                                RunSilentProcess("ipconfig.exe", "/flushdns");
                                return true;
                            }

                            // Request UAC elevation cleanly via PowerShell one-liner
                            string psCmd = unblock
                                ? $"$p='{hostsPath}'; if(Test-Path $p){{ $c = Get-Content $p | Where-Object {{ $_ -notmatch 'SentinelScan:{cleanTarget}$' }}; Set-Content -Path $p -Value $c -Encoding ASCII }}; ipconfig /flushdns"
                                : $"Add-Content -Path '{hostsPath}' -Value \"`r`n0.0.0.0 {cleanTarget} # SentinelScan:{cleanTarget}`r`n0.0.0.0 www.{cleanTarget} # SentinelScan:{cleanTarget}\" -Encoding ASCII; ipconfig /flushdns";

                            return RunWindowsNetOrHostsCommand("powershell.exe", $"-NoProfile -WindowStyle Hidden -Command \"{psCmd}\"", requireElevation: true);
                        }
                    }

                    if (OperatingSystem.IsMacOS() && !isIp)
                    {
                        const string macHosts = "/etc/hosts";
                        if (File.Exists(macHosts))
                        {
                            ModifyHostsFileDirectly(macHosts, cleanTarget, unblock);
                            return true;
                        }
                    }
                }
                catch
                {
                    // User declined UAC or lacked permissions
                }
                return false;
            });
        }

        private static void ModifyHostsFileDirectly(string hostsPath, string domain, bool unblock)
        {
            string marker = $"# SentinelScan:{domain}";
            List<string> lines = File.Exists(hostsPath)
                ? File.ReadAllLines(hostsPath).Where(l => !l.EndsWith(marker, StringComparison.OrdinalIgnoreCase)).ToList()
                : new List<string>();

            if (!unblock)
            {
                lines.Add($"0.0.0.0 {domain} {marker}");
                if (!domain.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add($"0.0.0.0 www.{domain} {marker}");
                }
            }

            File.WriteAllLines(hostsPath, lines, Encoding.ASCII);
        }

        private static bool IsWindowsAdministrator()
        {
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        private static bool RunWindowsNetOrHostsCommand(string fileName, string arguments, bool requireElevation)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                CreateNoWindow = !requireElevation,
                UseShellExecute = requireElevation,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            if (requireElevation)
            {
                psi.Verb = "runas";
            }

            using Process? p = Process.Start(psi);
            if (p == null) return false;
            p.WaitForExit(15000);
            return p.ExitCode == 0;
        }

        private static void RunSilentProcess(string fileName, string arguments)
        {
            try
            {
                using Process? p = Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                p?.WaitForExit(3000);
            }
            catch { }
        }

        private (string Name, string Path) ResolveProcessInfo(int pid, string? fallbackName)
        {
            if (pid <= 4)
            {
                return ("System", string.Empty);
            }

            if (_pidCache.TryGetValue(pid, out var cached) && (DateTime.UtcNow - cached.CachedUtc).TotalSeconds < 25)
            {
                return (cached.Name, cached.Path);
            }

            string name = string.IsNullOrWhiteSpace(fallbackName) ? $"PID {pid}" : fallbackName!;
            string path = string.Empty;

            try
            {
                using Process proc = Process.GetProcessById(pid);
                if (!string.IsNullOrWhiteSpace(proc.ProcessName))
                {
                    name = OperatingSystem.IsWindows() ? proc.ProcessName + ".exe" : proc.ProcessName;
                }
                try
                {
                    path = proc.MainModule?.FileName ?? string.Empty;
                }
                catch
                {
                    // Protected OS process
                }
            }
            catch
            {
                // Process already exited
            }

            _pidCache[pid] = (name, path, DateTime.UtcNow);
            return (name, path);
        }

        private string ResolveDomainOrQueueReverseDns(string ip)
        {
            if (_ipToDomainCache.TryGetValue(ip, out string? existing))
            {
                return existing;
            }

            if (!IsPrivateOrLinkLocalIp(ip) && _pendingReverseDns.TryAdd(ip, 1))
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        IPHostEntry hostEntry = await Dns.GetHostEntryAsync(ip).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(hostEntry.HostName) && !string.Equals(hostEntry.HostName, ip, StringComparison.OrdinalIgnoreCase))
                        {
                            _ipToDomainCache[ip] = hostEntry.HostName.TrimEnd('.');
                        }
                        else
                        {
                            _ipToDomainCache[ip] = string.Empty;
                        }
                    }
                    catch
                    {
                        _ipToDomainCache[ip] = string.Empty;
                    }
                    finally
                    {
                        _pendingReverseDns.TryRemove(ip, out _);
                    }
                });
            }

            return string.Empty;
        }

        private void SyncWindowsDnsCache()
        {
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "ipconfig.exe",
                    Arguments = "/displaydns",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true
                });

                if (proc == null) return;
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3000);

                string currentRecordName = string.Empty;
                foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;

                    string right = line.Substring(colon + 1).Trim();
                    if (string.IsNullOrEmpty(right)) continue;

                    if (line.Contains("Record Name", StringComparison.OrdinalIgnoreCase) ||
                        (!IPAddress.TryParse(right, out _) && right.Contains('.') && !right.Contains(' ') && line.Contains(". . .")))
                    {
                        if (!IPAddress.TryParse(right, out _) && right.Contains('.'))
                        {
                            currentRecordName = right.TrimEnd('.');
                        }
                    }
                    else if (!string.IsNullOrEmpty(currentRecordName) && IPAddress.TryParse(right, out IPAddress? parsedIp))
                    {
                        _ipToDomainCache[parsedIp.ToString()] = currentRecordName;
                    }
                }
            }
            catch
            {
                // Ignore if DNS Client service is disabled
            }
        }

        private static string GuessProtocolLabel(int port)
        {
            return port switch
            {
                443 or 8443 => "HTTPS",
                80 or 8080 => "HTTP",
                53 or 853 => "DNS",
                22 => "SSH",
                21 => "FTP",
                25 or 465 or 587 => "SMTP",
                993 or 143 => "IMAP",
                3389 => "RDP",
                445 => "SMB",
                _ => "TCP"
            };
        }

        private static bool IsLoopbackOrUnspecified(string ipStr)
        {
            if (!IPAddress.TryParse(ipStr, out IPAddress? ip)) return true;
            if (IPAddress.IsLoopback(ip)) return true;
            byte[] bytes = ip.GetAddressBytes();
            return bytes.All(b => b == 0);
        }

        private static bool IsPrivateOrLinkLocalIp(string ipStr)
        {
            if (!IPAddress.TryParse(ipStr, out IPAddress? ip)) return false;
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = ip.GetAddressBytes();
                return b[0] == 10 ||
                       (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                       (b[0] == 192 && b[1] == 168) ||
                       (b[0] == 169 && b[1] == 254);
            }
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
        }

        private sealed class RawSocketRow
        {
            public int Pid { get; set; }
            public string? FallbackProcName { get; set; }
            public string LocalEndpoint { get; set; } = string.Empty;
            public string RemoteIp { get; set; } = string.Empty;
            public int RemotePort { get; set; }
            public string State { get; set; } = "ESTABLISHED";
        }

        // --- Native Win32 iphlpapi GetExtendedTcpTable (IPv4, <2ms, zero console window) ---
        private const int AF_INET = 2;
        private const int TCP_TABLE_OWNER_PID_CONNECTIONS = 4;

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(
            IntPtr pTcpTable,
            ref int dwOutBufLen,
            bool sort,
            int ipVersion,
            int tblClass,
            uint reserved);

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcpRowOwnerPid
        {
            public uint state;
            public uint localAddr;
            public uint localPort;
            public uint remoteAddr;
            public uint remotePort;
            public uint owningPid;
        }

        private static List<RawSocketRow> ReadWindowsExtendedTcpTable()
        {
            var list = new List<RawSocketRow>();
            int bufSize = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref bufSize, false, AF_INET, TCP_TABLE_OWNER_PID_CONNECTIONS, 0);
            if (bufSize <= 0) return list;

            IntPtr tablePtr = Marshal.AllocHGlobal(bufSize);
            try
            {
                uint ret = GetExtendedTcpTable(tablePtr, ref bufSize, false, AF_INET, TCP_TABLE_OWNER_PID_CONNECTIONS, 0);
                if (ret != 0) return list;

                int numEntries = Marshal.ReadInt32(tablePtr);
                IntPtr rowPtr = IntPtr.Add(tablePtr, 4);
                int rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();

                for (int i = 0; i < numEntries; i++)
                {
                    MibTcpRowOwnerPid row = Marshal.PtrToStructure<MibTcpRowOwnerPid>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);

                    if (row.remoteAddr == 0) continue;

                    var localIp = new IPAddress(row.localAddr);
                    var remoteIp = new IPAddress(row.remoteAddr);
                    int lPort = IPAddress.NetworkToHostOrder((short)(row.localPort & 0xFFFF)) & 0xFFFF;
                    int rPort = IPAddress.NetworkToHostOrder((short)(row.remotePort & 0xFFFF)) & 0xFFFF;

                    list.Add(new RawSocketRow
                    {
                        Pid = (int)row.owningPid,
                        LocalEndpoint = $"{localIp}:{lPort}",
                        RemoteIp = remoteIp.ToString(),
                        RemotePort = rPort,
                        State = MapTcpState(row.state)
                    });
                }
            }
            finally
            {
                Marshal.FreeHGlobal(tablePtr);
            }

            return list;
        }

        private static string MapTcpState(uint state)
        {
            return state switch
            {
                3 => "SYN_SENT",
                4 => "SYN_RCVD",
                5 => "ESTABLISHED",
                6 => "FIN_WAIT1",
                7 => "FIN_WAIT2",
                8 => "CLOSE_WAIT",
                9 => "CLOSING",
                11 => "TIME_WAIT",
                _ => "ACTIVE"
            };
        }

        private static List<RawSocketRow> ReadMacOsLsofTcpConnections()
        {
            var list = new List<RawSocketRow>();
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/sbin/lsof",
                    Arguments = "-iTCP -n -P -F pcnT",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true
                });
                if (proc == null) return list;

                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3500);

                int curPid = 0;
                string curCmd = string.Empty;
                string lastEndpoints = string.Empty;

                foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    char tag = line[0];
                    string val = line.Substring(1).Trim();
                    switch (tag)
                    {
                        case 'p':
                            int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out curPid);
                            break;
                        case 'c':
                            curCmd = val;
                            break;
                        case 'n':
                            lastEndpoints = val;
                            break;
                        case 'T':
                            if (val.StartsWith("ST=", StringComparison.Ordinal) && lastEndpoints.Contains("->", StringComparison.Ordinal))
                            {
                                string st = val.Substring(3);
                                int arrow = lastEndpoints.IndexOf("->", StringComparison.Ordinal);
                                string localPart = lastEndpoints.Substring(0, arrow);
                                string remotePart = lastEndpoints.Substring(arrow + 2);
                                int lastColon = remotePart.LastIndexOf(':');
                                if (lastColon > 0 && int.TryParse(remotePart.Substring(lastColon + 1), out int rPort))
                                {
                                    string rIp = remotePart.Substring(0, lastColon).Trim('[', ']');
                                    list.Add(new RawSocketRow
                                    {
                                        Pid = curPid,
                                        FallbackProcName = curCmd,
                                        LocalEndpoint = localPart,
                                        RemoteIp = rIp,
                                        RemotePort = rPort,
                                        State = st
                                    });
                                }
                            }
                            break;
                    }
                }
            }
            catch
            {
                // Ignore if lsof unavailable
            }

            return list;
        }

        private void InspectActiveWebcamAccess()
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    InspectWindowsRegistryWebcamConsent(@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam");
                    InspectWindowsRegistryWebcamConsent(@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam\NonPackaged");
                }
                else if (OperatingSystem.IsMacOS())
                {
                    using var proc = Process.Start(new ProcessStartInfo
                    {
                        FileName = "/usr/sbin/lsof",
                        Arguments = "-n -F pc /Library/CoreMediaIO/Plug-Ins/DAL",
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    });
                    if (proc != null)
                    {
                        string output = proc.StandardOutput.ReadToEnd();
                        proc.WaitForExit(2000);
                        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (line.Length > 1 && line[0] == 'c')
                            {
                                string appName = line.Substring(1).Trim();
                                if (!string.IsNullOrEmpty(appName) &&
                                    !string.Equals(appName, "avconferenced", StringComparison.OrdinalIgnoreCase) &&
                                    !string.Equals(appName, "appleh13camerad", StringComparison.OrdinalIgnoreCase))
                                {
                                    RaiseWebcamAlertOnce(appName);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore if OS consent store or device query is restricted
            }
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private void InspectWindowsRegistryWebcamConsent(string subKeyPath)
        {
            using Microsoft.Win32.RegistryKey? baseKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(subKeyPath, writable: false);
            if (baseKey == null) return;

            foreach (string childName in baseKey.GetSubKeyNames())
            {
                if (string.Equals(childName, "NonPackaged", StringComparison.OrdinalIgnoreCase)) continue;
                using Microsoft.Win32.RegistryKey? appKey = baseKey.OpenSubKey(childName, writable: false);
                if (appKey == null) continue;

                long startTime = Convert.ToInt64(appKey.GetValue("LastUsedTimeStart") ?? 0L);
                long stopTime = Convert.ToInt64(appKey.GetValue("LastUsedTimeStop") ?? 0L);

                // In Windows CapabilityAccessManager, LastUsedTimeStart > 0 and LastUsedTimeStop == 0 means camera is LIVE right now!
                if (startTime > 0 && stopTime == 0)
                {
                    string readable = childName.Replace('#', '\\');
                    string shortName = Path.GetFileName(readable);
                    if (string.IsNullOrWhiteSpace(shortName)) shortName = childName;
                    RaiseWebcamAlertOnce(shortName);
                }
            }
        }

        private void RaiseWebcamAlertOnce(string appDisplayName)
        {
            bool shouldAlert;
            lock (_alertedWebcamApps)
            {
                shouldAlert = _alertedWebcamApps.Add(appDisplayName);
            }

            if (shouldAlert)
            {
                string msg = $"Webcam Monitor: '{appDisplayName}' is actively accessing your camera.";
                SecurityAlertRaised?.Invoke(this, msg);
                _notifications?.Notify("Webcam Access Detected", msg, NotificationCategory.VirusThreat, NotificationTone.Warning);
            }
        }

        public void Dispose()
        {
            StopMonitoring();
        }
    }
}
