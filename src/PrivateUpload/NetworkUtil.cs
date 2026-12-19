using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace PrivateUpload;

internal sealed class LanAddress
{
    public string InterfaceName { get; init; } = "";
    public string Description { get; init; } = "";
    public string IpAddress { get; init; } = "";
    public bool HasGateway { get; init; }
    public NetworkInterfaceType Type { get; init; }

    public override string ToString() => $"{InterfaceName} · {IpAddress}";
}

internal static class NetworkUtil
{
    private static readonly Regex VirtualPattern = new(
        @"Hyper-V|vEthernet|WSL|Docker|VMware|VirtualBox|TAP-Windows|WireGuard|Tailscale|ZeroTier|Clash|FlClash|VPN|Loopback|Bluetooth|蓝牙|Virtual|Pseudo",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<LanAddress> GetLanAddresses()
    {
        var list = new List<LanAddress>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                string name = nic.Name ?? "";
                string desc = nic.Description ?? "";
                if (VirtualPattern.IsMatch(name) || VirtualPattern.IsMatch(desc)) continue;

                IPInterfaceProperties props = nic.GetIPProperties();
                bool hasGateway = props.GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !g.Address.Equals(IPAddress.Any));

                foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    IPAddress ip = ua.Address;
                    if (IPAddress.IsLoopback(ip)) continue;
                    byte[] bytes = ip.GetAddressBytes();
                    if (bytes[0] == 169 && bytes[1] == 254) continue;
                    if (bytes[0] == 198 && (bytes[1] == 18 || bytes[1] == 19)) continue;
                    if (bytes[0] == 0) continue;

                    list.Add(new LanAddress
                    {
                        InterfaceName = name,
                        Description = desc,
                        IpAddress = ip.ToString(),
                        HasGateway = hasGateway,
                        Type = nic.NetworkInterfaceType,
                    });
                }
            }
        }
        catch
        {
        }

        return list
            .OrderByDescending(a => a.HasGateway)
            .ThenBy(a => TypeRank(a.Type))
            .ThenBy(a => a.InterfaceName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.IpAddress, StringComparer.Ordinal)
            .ToList();
    }

    public static LanAddress SelectAddress(string preferIp)
    {
        List<LanAddress> list = GetLanAddresses();
        if (!string.IsNullOrWhiteSpace(preferIp))
        {
            LanAddress chosen = list.FirstOrDefault(a =>
                string.Equals(a.IpAddress, preferIp, StringComparison.OrdinalIgnoreCase));
            if (chosen != null) return chosen;
        }
        return list.FirstOrDefault();
    }

    private static int TypeRank(NetworkInterfaceType type)
    {
        return type switch
        {
            NetworkInterfaceType.Wireless80211 => 0,
            NetworkInterfaceType.Ethernet => 1,
            NetworkInterfaceType.GigabitEthernet => 2,
            NetworkInterfaceType.FastEthernetT => 3,
            NetworkInterfaceType.FastEthernetFx => 4,
            _ => 6,
        };
    }
}
