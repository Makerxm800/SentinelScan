using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class FirewallInspectorService
    {
        private const string PolicyBaseKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy";

        public List<FirewallProfileStatus> GetFirewallProfiles()
        {
            return new List<FirewallProfileStatus>
            {
                ReadProfile("Domain Profile", "DomainProfile"),
                ReadProfile("Private Profile", "StandardProfile"),
                ReadProfile("Public Profile", "PublicProfile")
            };
        }

        private static FirewallProfileStatus ReadProfile(string displayName, string subKeyName)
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
