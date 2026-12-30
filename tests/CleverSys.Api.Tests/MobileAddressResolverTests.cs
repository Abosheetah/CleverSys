using System.Net;
using System.Net.NetworkInformation;
using CleverSys.Api.Hosting;

namespace CleverSys.Api.Tests;

/// <summary>
/// قواعد تحديد العنوان اللي الموبايل يكتبه: Tailscale أولًا، وبعده الشبكة المحلية،
/// وممنوع يظهر عنوان افتراضي (127.0.0.1) أو عنوان لينك-لوكال في أي حالة.
/// </summary>
public sealed class MobileAddressResolverTests
{
    private static NetworkAdapterInfo Adapter(
        string name,
        NetworkInterfaceType type,
        OperationalStatus status,
        params string[] addresses) =>
        new(
            name,
            name,
            type,
            status,
            addresses.Select(IPAddress.Parse).ToList());

    [Fact]
    public void Uses_tailscale_address_when_it_exists()
    {
        var adapters = new[]
        {
            Adapter("Ethernet", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "192.168.1.20"),
            Adapter("Tailscale", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "100.101.102.103"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal(MobileAddressKind.Tailscale, result.Kind);
        Assert.Equal("100.101.102.103", result.Address);
        Assert.Equal("http://100.101.102.103:5080", result.Url(5080));
    }

    [Fact]
    public void Tailscale_address_wins_even_when_lan_comes_first()
    {
        var adapters = new[]
        {
            Adapter("Wi-Fi", NetworkInterfaceType.Wireless80211, OperationalStatus.Up, "192.168.0.15"),
            Adapter("Tailscale", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "100.64.0.9"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal(MobileAddressKind.Tailscale, result.Kind);
        Assert.Equal("100.64.0.9", result.Address);
    }

    [Fact]
    public void Falls_back_to_lan_address_when_tailscale_is_not_installed()
    {
        var adapters = new[]
        {
            Adapter("Loopback", NetworkInterfaceType.Loopback, OperationalStatus.Up, "127.0.0.1"),
            Adapter("Wi-Fi", NetworkInterfaceType.Wireless80211, OperationalStatus.Up, "192.168.1.44"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal(MobileAddressKind.Lan, result.Kind);
        Assert.Equal("192.168.1.44", result.Address);
    }

    [Fact]
    public void Reports_tailscale_installed_but_not_connected_instead_of_a_lan_address()
    {
        var adapters = new[]
        {
            Adapter("Ethernet", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "192.168.1.20"),
            Adapter("Tailscale", NetworkInterfaceType.Ethernet, OperationalStatus.Down),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal(MobileAddressKind.TailscaleNotConnected, result.Kind);
        Assert.Null(result.Address);
        Assert.Null(result.Url(5080));
    }

    [Fact]
    public void Never_returns_loopback_or_link_local_addresses()
    {
        var adapters = new[]
        {
            Adapter("Loopback", NetworkInterfaceType.Loopback, OperationalStatus.Up, "127.0.0.1"),
            Adapter("Ethernet", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "169.254.10.20"),
            Adapter("vEthernet (WSL)", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "172.20.0.1"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        // 172.20.0.1 عنوان خاص فبيتقبل كحل أخير، لكن الافتراضي واللينك-لوكال لا.
        Assert.NotEqual("127.0.0.1", result.Address);
        Assert.NotEqual("169.254.10.20", result.Address);
    }

    [Fact]
    public void Prefers_a_real_network_card_over_a_virtual_one()
    {
        var adapters = new[]
        {
            Adapter("vEthernet (Default Switch)", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "192.168.232.1"),
            Adapter("Wi-Fi", NetworkInterfaceType.Wireless80211, OperationalStatus.Up, "192.168.1.44"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal("192.168.1.44", result.Address);
    }

    [Fact]
    public void Skips_down_adapters()
    {
        var adapters = new[]
        {
            Adapter("Wi-Fi", NetworkInterfaceType.Wireless80211, OperationalStatus.Down, "192.168.1.44"),
            Adapter("Ethernet", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "10.0.0.7"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal("10.0.0.7", result.Address);
    }

    [Fact]
    public void Returns_none_when_there_is_no_usable_address()
    {
        var adapters = new[]
        {
            Adapter("Loopback", NetworkInterfaceType.Loopback, OperationalStatus.Up, "127.0.0.1"),
        };

        var result = MobileAddressResolver.Resolve(adapters);

        Assert.Equal(MobileAddressKind.None, result.Kind);
        Assert.Null(result.Url(5080));
    }

    [Theory]
    [InlineData("100.64.0.1", true)]
    [InlineData("100.127.255.254", true)]
    [InlineData("100.63.255.255", false)]
    [InlineData("100.128.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("127.0.0.1", false)]
    public void Recognises_the_tailscale_cgnat_range(string address, bool expected)
    {
        Assert.Equal(expected, MobileAddressResolver.IsTailscaleAddress(IPAddress.Parse(address)));
    }

    [Fact]
    public void ResolveAll_returns_tailscale_first_then_lan()
    {
        var adapters = new[]
        {
            Adapter("Wi-Fi", NetworkInterfaceType.Wireless80211, OperationalStatus.Up, "192.168.1.30"),
            Adapter("Tailscale", NetworkInterfaceType.Ethernet, OperationalStatus.Up, "100.101.102.103"),
        };

        var all = MobileAddressResolver.ResolveAll(adapters);

        Assert.Equal(2, all.Count);
        Assert.Equal(MobileAddressKind.Tailscale, all[0].Kind);
        Assert.Equal("http://100.101.102.103:5080", all[0].Url(5080));
        Assert.Equal(MobileAddressKind.Lan, all[1].Kind);
        Assert.Equal("http://192.168.1.30:5080", all[1].Url(5080));
    }

    [Fact]
    public void ResolveAll_explains_when_tailscale_is_installed_but_offline()
    {
        var adapters = new[]
        {
            Adapter("Tailscale", NetworkInterfaceType.Ethernet, OperationalStatus.Down, "100.64.0.9"),
        };

        var all = MobileAddressResolver.ResolveAll(adapters);

        Assert.Single(all);
        Assert.Equal(MobileAddressKind.TailscaleNotConnected, all[0].Kind);
        Assert.False(all[0].HasAddress);
    }

    [Fact]
    public void ResolveAll_reports_no_address_when_there_is_no_network()
    {
        var all = MobileAddressResolver.ResolveAll(Array.Empty<NetworkAdapterInfo>());

        Assert.Single(all);
        Assert.Equal(MobileAddressKind.None, all[0].Kind);
    }
}
