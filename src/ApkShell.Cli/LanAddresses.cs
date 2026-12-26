using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace ApkShell.Cli;

// One private IPv4 address of this PC, with what decides whether a phone can reach it.
internal sealed record LanAddress(string Adapter, IPAddress Address, int PrefixLength, bool HasGateway, bool IsVirtual, uint Metric);

internal static partial class LanAddresses {
    private static readonly string[] VirtualWords = [
        "virtual", "hyper-v", "vethernet", "vmware", "host-only", "docker", "wsl", "vpn", "wireguard", "wintun",
        "tap-", "tunnel", "zerotier", "tailscale", "openvpn", "loopback",
    ];

    // The address a phone most likely reaches comes first.
    public static List<LanAddress> Find() {
        var found = new List<LanAddress>();
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces()) {
            if (adapter.OperationalStatus != OperationalStatus.Up) continue;
            if (adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            if (!adapter.Supports(NetworkInterfaceComponent.IPv4)) continue;
            IPInterfaceProperties properties = adapter.GetIPProperties();
            bool gateway = properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
            bool isVirtual = adapter.NetworkInterfaceType == NetworkInterfaceType.Ppp || LooksVirtual(adapter.Name + " " + adapter.Description);
            uint metric = Metric(properties.GetIPv4Properties().Index);
            found.AddRange(properties.UnicastAddresses
                .Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(u.Address))
                .Select(u => new LanAddress(adapter.Name, u.Address, u.PrefixLength, gateway, isVirtual, metric)));
        }
        return Rank(found);
    }

    // A virtual switch with a gateway can be the real network, so the gateway counts most.
    internal static List<LanAddress> Rank(IEnumerable<LanAddress> addresses) =>
        addresses.OrderByDescending(a => a.HasGateway).ThenBy(a => a.IsVirtual).ThenBy(a => a.Metric).ToList();

    internal static bool LooksVirtual(string adapter) => VirtualWords.Any(w => adapter.Contains(w, StringComparison.OrdinalIgnoreCase));

    internal static bool IsPrivate(IPAddress address) {
        byte[] b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }

    // The other addresses of the network; of a large one, only the 254 nearest.
    internal static IEnumerable<IPAddress> Neighbours(IPAddress address, int prefixLength) {
        uint own = ToNumber(address);
        uint mask = uint.MaxValue << (32 - Math.Clamp(prefixLength, 24, 30));
        for (uint host = (own & mask) + 1; host < (own | ~mask); host++)
            if (host != own) yield return new IPAddress([(byte)(host >> 24), (byte)(host >> 16), (byte)(host >> 8), (byte)host]);
    }

    // Some networks lose the broadcast a phone uses to find this PC, so the PC speaks first.
    public static async Task Greet(IPAddress address, int prefixLength, CancellationToken stop) {
        if (IPAddress.IsLoopback(address)) return;
        try {
            using var udp = new UdpClient(new IPEndPoint(address, 0));
            while (true) {
                int sent = 0;
                foreach (IPAddress neighbour in Neighbours(address, prefixLength)) {
                    try {
                        // Port 9 is "discard": nothing answers, but the phone learns where this PC is.
                        await udp.SendAsync(new byte[1], new IPEndPoint(neighbour, 9), stop);
                    } catch (SocketException) {
                    }
                    if (++sent % 32 == 0) await Task.Delay(50, stop);
                }
                await Task.Delay(TimeSpan.FromSeconds(15), stop);
            }
        } catch (Exception ex) when (ex is OperationCanceledException or SocketException) {
        }
    }

    private static uint ToNumber(IPAddress address) {
        byte[] b = address.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    // .NET does not show the metric; the offsets are those of MIB_IPINTERFACE_ROW.
    private static uint Metric(int index) {
        var row = new byte[168];
        BitConverter.TryWriteBytes(row, (ushort)AddressFamily.InterNetwork);
        BitConverter.TryWriteBytes(row.AsSpan(16), index);
        return GetIpInterfaceEntry(row) == 0 ? BitConverter.ToUInt32(row, 148) : uint.MaxValue;
    }

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetIpInterfaceEntry([In, Out] byte[] row);
}
