using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CleverSys.Api.Hosting;

/// <summary>نوع العنوان اللي بيتعرض لصاحب المحل — بيقول للموبايل لازم يكون متصل بإيه.</summary>
public enum MobileAddressKind
{
    /// <summary>عنوان Tailscale (نطاق 100.64.0.0/10) — الموبايل يوصل من أي مكان.</summary>
    Tailscale,

    /// <summary>عنوان الشبكة المحلية — الموبايل لازم يكون على نفس الواي فاي.</summary>
    Lan,

    /// <summary>Tailscale متثبت على الجهاز بس مش متصل، فمفيش عنوان نافع.</summary>
    TailscaleNotConnected,

    /// <summary>مفيش أي عنوان شبكة صالح.</summary>
    None,
}

/// <summary>
/// كارت شبكة كما هو لحظة الفحص. بنفصل "القراءة" عن "القرار" عشان القرار يتختبر
/// بقائمة كروت مصطنعة بلا شبكة حقيقية (اختبارات <c>CleverSys.Api.Tests</c>).
/// </summary>
public sealed record NetworkAdapterInfo(
    string Name,
    string Description,
    NetworkInterfaceType Type,
    OperationalStatus Status,
    IReadOnlyList<IPAddress> Addresses);

/// <summary>نتيجة تحديد العنوان: النوع + العنوان نفسه + اسم كارت الشبكة اللي جه منه.</summary>
public sealed record MobileAddressInfo(MobileAddressKind Kind, string? Address, string AdapterName = "")
{
    public bool HasAddress => !string.IsNullOrWhiteSpace(Address);

    /// <summary>العنوان الكامل اللي يكتبه في التطبيق — مثال: http://100.101.102.103:5080</summary>
    public string? Url(int port) => HasAddress ? $"http://{Address}:{port}" : null;
}

/// <summary>
/// تحديد العنوان اللي الموبايل يستخدمه:
/// ١) عنوان Tailscale لو موجود (من غير أي اعتماد على أداة tailscale أو إنها على PATH —
///    Tailscale بيعرّف نفسه على الجهاز كواجهة شبكة بعنوان من نطاق 100.64.0.0/10).
/// ٢) لو Tailscale متثبت بس مش متصل: بنقول كده صريح بدل ما نعرض عنوان محلي غالبًا مش هيفيده.
/// ٣) لو مفيش Tailscale: عنوان الشبكة المحلية، مع توضيح إنه محلي.
/// العناوين المحلية/الافتراضية (127.0.0.1 و ::1) مبتظهرش أبدًا لأنها مش بتنفع من الموبايل.
/// </summary>
public static class MobileAddressResolver
{
    public const int DefaultPort = 5080;

    public static MobileAddressInfo Resolve() => Resolve(ReadAdapters());

    /// <summary>قراءة كروت الشبكة الحقيقية. أي كارت بيرفض يقرأ إعداداته بيتخطّى بدل ما يوقف الشاشة.</summary>
    public static IReadOnlyList<NetworkAdapterInfo> ReadAdapters()
    {
        var result = new List<NetworkAdapterInfo>();

        NetworkInterface[] adapters;
        try
        {
            adapters = NetworkInterface.GetAllNetworkInterfaces();
        }
        catch (NetworkInformationException)
        {
            return result;
        }
        catch (PlatformNotSupportedException)
        {
            return result;
        }

        foreach (var adapter in adapters)
        {
            IReadOnlyList<IPAddress> addresses;
            try
            {
                addresses = adapter.GetIPProperties().UnicastAddresses
                    .Select(unicast => unicast.Address)
                    .ToList();
            }
            catch (NetworkInformationException)
            {
                addresses = Array.Empty<IPAddress>();
            }
            catch (PlatformNotSupportedException)
            {
                addresses = Array.Empty<IPAddress>();
            }

            result.Add(new NetworkAdapterInfo(
                adapter.Name,
                adapter.Description ?? string.Empty,
                adapter.NetworkInterfaceType,
                adapter.OperationalStatus,
                addresses));
        }

        return result;
    }

    /// <summary>القرار النهائي من قائمة كروت (الحقيقية أو المصطنعة في الاختبارات).</summary>
    public static MobileAddressInfo Resolve(IEnumerable<NetworkAdapterInfo> adapters)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        var list = adapters as IReadOnlyList<NetworkAdapterInfo> ?? adapters.ToList();

        // ١) عنوان Tailscale على كارت شغال.
        foreach (var adapter in list)
        {
            if (adapter.Status != OperationalStatus.Up)
            {
                continue;
            }

            foreach (var address in adapter.Addresses)
            {
                if (IsTailscaleAddress(address))
                {
                    return new MobileAddressInfo(MobileAddressKind.Tailscale, address.ToString(), adapter.Name);
                }
            }
        }

        // ٢) كارت Tailscale موجود بس من غير عنوان = متثبت ومش متصل.
        var tailscaleAdapter = list.FirstOrDefault(IsTailscaleAdapter);
        if (tailscaleAdapter is not null)
        {
            return new MobileAddressInfo(MobileAddressKind.TailscaleNotConnected, null, tailscaleAdapter.Name);
        }

        // ٣) الشبكة المحلية: نفضّل عنوان خاص (192.168/10/172.16) ونتخطى الافتراضي واللينك-لوكال.
        var lan = PickLanAddress(list, privateOnly: true) ?? PickLanAddress(list, privateOnly: false);
        return lan is null
            ? new MobileAddressInfo(MobileAddressKind.None, null)
            : new MobileAddressInfo(MobileAddressKind.Lan, lan.Value.Address.ToString(), lan.Value.Name);
    }

    /// <summary>
    /// كل العناوين النافعة اللي الموبايل ممكن يدخل بيها — تايل سكال الأول (يوصل من أي مكان)
    /// وبعده عنوان الشبكة المحلية. لو مفيش عنوان نافع بيرجع عنصر واحد بيقول السبب
    /// (تايل سكال متثبت ومش متصل / مفيش شبكة) عشان الشاشة تعرض سبب واضح بدل فراغ.
    /// </summary>
    public static IReadOnlyList<MobileAddressInfo> ResolveAll() => ResolveAll(ReadAdapters());

    /// <summary>نفس القرار لكن من كروت شبكة جاهزة (بتتختبر بكروت مصطنعة).</summary>
    public static IReadOnlyList<MobileAddressInfo> ResolveAll(IEnumerable<NetworkAdapterInfo> adapters)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        var list = adapters as IReadOnlyList<NetworkAdapterInfo> ?? adapters.ToList();
        var result = new List<MobileAddressInfo>();

        foreach (var adapter in list)
        {
            if (adapter.Status != OperationalStatus.Up)
            {
                continue;
            }

            foreach (var address in adapter.Addresses)
            {
                if (IsTailscaleAddress(address))
                {
                    result.Add(new MobileAddressInfo(MobileAddressKind.Tailscale, address.ToString(), adapter.Name));
                }
            }
        }

        var lan = PickLanAddress(list, privateOnly: true) ?? PickLanAddress(list, privateOnly: false);
        if (lan is not null)
        {
            result.Add(new MobileAddressInfo(MobileAddressKind.Lan, lan.Value.Address.ToString(), lan.Value.Name));
        }

        if (result.Count == 0)
        {
            result.Add(list.Any(IsTailscaleAdapter)
                ? new MobileAddressInfo(MobileAddressKind.TailscaleNotConnected, null, string.Empty)
                : new MobileAddressInfo(MobileAddressKind.None, null));
        }

        return result;
    }

    /// <summary>هل العنوان من نطاق Tailscale (100.64.0.0/10)؟</summary>
    public static bool IsTailscaleAddress(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (!address.IsIPv4MappedToIPv6)
            {
                return false;
            }

            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        return bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127;
    }

    private static bool IsTailscaleAdapter(NetworkAdapterInfo adapter)
    {
        var name = adapter.Name ?? string.Empty;
        var description = adapter.Description ?? string.Empty;
        return name.Contains("tailscale", StringComparison.OrdinalIgnoreCase)
            || description.Contains("tailscale", StringComparison.OrdinalIgnoreCase);
    }

    private static (IPAddress Address, string Name)? PickLanAddress(IEnumerable<NetworkAdapterInfo> adapters, bool privateOnly)
    {
        foreach (var adapter in adapters.OrderByDescending(LanScore))
        {
            if (adapter.Status != OperationalStatus.Up || adapter.Type == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (var address in adapter.Addresses)
            {
                if (address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                if (IPAddress.IsLoopback(address) || IsTailscaleAddress(address) || IsLinkLocal(address))
                {
                    continue;
                }

                if (privateOnly && !IsPrivate(address))
                {
                    continue;
                }

                return (address, adapter.Name);
            }
        }

        return null;
    }

    /// <summary>ترتيب الأفضلية: إيثرنت/واي فاي حقيقي قبل كروت افتراضية (Hyper-V / WSL / VPN).</summary>
    private static int LanScore(NetworkAdapterInfo adapter)
    {
        var name = adapter.Name ?? string.Empty;
        var description = adapter.Description ?? string.Empty;
        var looksVirtual = name.Contains("vEthernet", StringComparison.OrdinalIgnoreCase)
            || description.Contains("virtual", StringComparison.OrdinalIgnoreCase)
            || description.Contains("vmware", StringComparison.OrdinalIgnoreCase)
            || description.Contains("hyper-v", StringComparison.OrdinalIgnoreCase)
            || description.Contains("wsl", StringComparison.OrdinalIgnoreCase);

        if (adapter.Type is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
        {
            return looksVirtual ? 1 : 2;
        }

        return 0;
    }

    private static bool IsLinkLocal(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes[0] == 169 && bytes[1] == 254;
    }

    private static bool IsPrivate(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10
            || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            || (bytes[0] == 192 && bytes[1] == 168);
    }
}
