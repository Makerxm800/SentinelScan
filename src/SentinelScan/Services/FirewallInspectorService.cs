using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using Microsoft.Win32;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class FirewallInspectorService
    {
        private const string PolicyBaseKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy";

        public List<FirewallProfileStatus> GetFirewallProfiles()
        {
            if (OperatingSystem.IsWindows())
            {
                return new List<FirewallProfileStatus>
                {
                    ReadWindowsProfile("Domain Profile", "DomainProfile"),
                    ReadWindowsProfile("Private Profile", "StandardProfile"),
                    ReadWindowsProfile("Public Profile", "PublicProfile")
                };
            }

            if (OperatingSystem.IsMacOS())
            {
                return ReadMacFirewallProfiles();
            }

            return new List<FirewallProfileStatus>();
        }

        [SupportedOSPlatform("windows")]
        private static FirewallProfileStatus ReadWindowsProfile(string displayName, string subKeyName)
        {
            var status = new FirewallProfileStatus
            {
                ProfileName = displayName,
                Enabled = true,
                DefaultInboundAction = "Block",
                DefaultOutboundAction = "Allow"
            };

            try
            {
                using RegistryKey? key = Registry.LocalMachine.OpenSubKey($"{PolicyBaseKey}\\{subKeyName}", writable: false);
                if (key != null)
                {
                    object? enabledVal = key.GetValue("EnableFirewall");
                    if (enabledVal != null)
                    {
                        status.Enabled = Convert.ToInt32(enabledVal) != 0;
                    }

                    object? inboundVal = key.GetValue("DefaultInboundAction");
                    if (inboundVal != null)
                    {
                        status.DefaultInboundAction = Convert.ToInt32(inboundVal) == 0 ? "Allow" : "Block";
                    }

                    object? outboundVal = key.GetValue("DefaultOutboundAction");
                    if (outboundVal != null)
                    {
                        status.DefaultOutboundAction = Convert.ToInt32(outboundVal) == 1 ? "Block" : "Allow";
                    }
                }
            }
            catch
            {
                // Keep safe defaults if registry query is restricted
            }

            return status;
        }

        private static List<FirewallProfileStatus> ReadMacFirewallProfiles()
        {
            bool globalEnabled = false;
            bool stealthEnabled = false;
            const string fwTool = "/usr/libexec/ApplicationFirewall/socketfilterfw";

            if (File.Exists(fwTool))
            {
                string globalOut = RunReadOnlyCommand(fwTool, "--getglobalstate");
                globalEnabled = globalOut.Contains("enabled", StringComparison.OrdinalIgnoreCase);

                string stealthOut = RunReadOnlyCommand(fwTool, "--getstealthmode");
                stealthEnabled = stealthOut.Contains("enabled", StringComparison.OrdinalIgnoreCase);
            }

            return new List<FirewallProfileStatus>
            {
                new FirewallProfileStatus
                {
                    ProfileName = "Application Firewall",
                    Enabled = globalEnabled,
                    DefaultInboundAction = globalEnabled ? "Filter" : "Allow",
                    DefaultOutboundAction = "Allow"
                },
                new FirewallProfileStatus
                {
                    ProfileName = "Stealth Mode",
                    Enabled = stealthEnabled,
                    DefaultInboundAction = stealthEnabled ? "Drop Probes" : "Standard",
                    DefaultOutboundAction = "Allow"
                },
                new FirewallProfileStatus
                {
                    ProfileName = "Signed Apps Policy",
                    Enabled = true,
                    DefaultInboundAction = "Verified",
                    DefaultOutboundAction = "Allow"
                }
            };
        }

        private static string RunReadOnlyCommand(string exePath, string argument)
        {
            try
            {
                var psi = new ProcessStartInfo(exePath)
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                psi.ArgumentList.Add(argument);

                using Process? p = Process.Start(psi);
                if (p == null)
                {
                    return string.Empty;
                }

                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(1500);
                return output;
            }
            catch
            {
                return string.Empty;
            }
        }

        public List<NetworkConnectionEntry> GetActiveNetworkConnections()
        {
            var list = new List<NetworkConnectionEntry>();

            try
            {
                IPGlobalProperties props = IPGlobalProperties.GetIPGlobalProperties();

                TcpConnectionInformation[] tcpConns = props.GetActiveTcpConnections();
                foreach (TcpConnectionInformation conn in tcpConns)
                {
                    list.Add(new NetworkConnectionEntry
                    {
                        Protocol = "TCP",
                        LocalEndpoint = FormatEndpoint(conn.LocalEndPoint),
                        RemoteEndpoint = FormatEndpoint(conn.RemoteEndPoint),
                        State = conn.State.ToString(),
                        Scope = ClassifyAddressScope(conn.RemoteEndPoint.Address)
                    });
                }

                IPEndPoint[] tcpListeners = props.GetActiveTcpListeners();
                foreach (IPEndPoint ep in tcpListeners)
                {
                    list.Add(new NetworkConnectionEntry
                    {
                        Protocol = "TCP",
                        LocalEndpoint = FormatEndpoint(ep),
                        RemoteEndpoint = "*:*",
                        State = "Listening",
                        Scope = ClassifyAddressScope(ep.Address)
                    });
                }

                IPEndPoint[] udpListeners = props.GetActiveUdpListeners();
                foreach (IPEndPoint ep in udpListeners)
                {
                    list.Add(new NetworkConnectionEntry
                    {
                        Protocol = "UDP",
                        LocalEndpoint = FormatEndpoint(ep),
                        RemoteEndpoint = "*:*",
                        State = "Bound",
                        Scope = ClassifyAddressScope(ep.Address)
                    });
                }
            }
            catch
            {
                // Ignore if network stack query fails
            }

            return list;
        }

        private static string FormatEndpoint(IPEndPoint ep)
        {
            if (ep.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                return $"[{ep.Address}]:{ep.Port}";
            }
            return $"{ep.Address}:{ep.Port}";
        }

        private static string ClassifyAddressScope(IPAddress address)
        {
            if (IPAddress.IsLoopback(address))
            {
                return "Loopback (Local)";
            }

            if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            {
                return "All Interfaces";
            }

            byte[] bytes = address.GetAddressBytes();
            if (bytes.Length == 4)
            {
                if (bytes[0] == 10 ||
                    (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                    (bytes[0] == 192 && bytes[1] == 168))
                {
                    return "LAN / Private";
                }
            }

            return "External / Public";
        }
    }
}
