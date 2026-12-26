using System.Net;
using ApkShell.Cli;
using NUnit.Framework;

namespace ApkShell.Cli.Tests;

[TestFixture]
public class LanAddressTests {
    private static LanAddress Address(string name, bool gateway, bool isVirtual, uint metric) =>
        new(name, IPAddress.Parse("192.168.1.2"), 24, gateway, isVirtual, metric);

    [TestCase("192.168.1.20", true)]
    [TestCase("10.0.0.5", true)]
    [TestCase("172.20.1.1", true)]
    [TestCase("172.32.1.1", false)]
    [TestCase("169.254.10.1", false)]
    [TestCase("8.8.8.8", false)]
    public void OnlyPrivateAddressesAreOffered(string address, bool expected) {
        Assert.That(LanAddresses.IsPrivate(IPAddress.Parse(address)), Is.EqualTo(expected));
    }

    [Test]
    public void TheRealNetworkComesBeforeVirtualOnes() {
        LanAddress[] found = [
            Address("host-only", false, true, 1), Address("vpn", true, true, 1), Address("cable", false, false, 5),
            Address("wifi", true, false, 35), Address("ethernet", true, false, 25),
        ];
        Assert.That(LanAddresses.Rank(found).Select(a => a.Adapter), Is.EqualTo(new[] { "ethernet", "wifi", "vpn", "cable", "host-only" }));
    }

    [TestCase("Ethernet 2 VirtualBox Host-Only Ethernet Adapter", true)]
    [TestCase("vEthernet (WSL) Hyper-V Virtual Ethernet Adapter", true)]
    [TestCase("Local Area Connection TAP-Windows Adapter V9", true)]
    [TestCase("Wi-Fi Intel(R) Wi-Fi 6 AX201 160MHz", false)]
    [TestCase("Ethernet Realtek PCIe GbE Family Controller", false)]
    public void VirtualAdaptersAreRecognized(string adapter, bool expected) {
        Assert.That(LanAddresses.LooksVirtual(adapter), Is.EqualTo(expected));
    }

    [TestCase("192.168.1.20", 24, 253, "192.168.1.1", "192.168.1.254")]
    [TestCase("10.1.2.3", 8, 253, "10.1.2.1", "10.1.2.254")]
    [TestCase("192.168.1.130", 25, 125, "192.168.1.129", "192.168.1.254")]
    public void TheGreetingStaysOnTheNearestNetwork(string address, int prefix, int count, string first, string last) {
        List<string> hosts = LanAddresses.Neighbours(IPAddress.Parse(address), prefix).Select(a => a.ToString()).ToList();
        Assert.That(hosts, Has.Count.EqualTo(count).And.No.Member(address));
        Assert.That((hosts[0], hosts[^1]), Is.EqualTo((first, last)));
    }

    [Test]
    public void EveryAddressOfThisPcHasAMetric() {
        Assert.That(LanAddresses.Find().Select(a => a.Metric), Has.None.EqualTo(uint.MaxValue));
    }
}
