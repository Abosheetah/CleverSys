using CleverSys.App.Services.Printing;

namespace CleverSys.ComponentTests.Support;

/// <summary>
/// بديل قائمة طوابير ويندوز في اختبارات المكوّنات — الاختبارات مش بتعتمد على طابعات الجهاز.
/// الافتراضي: أي اسم بيتعامل كأنه مثبت، عشان الاختبارات تبقى زي ما هي على ويندوز ولينكس.
/// </summary>
public sealed class FakeInstalledPrinterProvider : IInstalledPrinterProvider
{
    private readonly IReadOnlyList<string> _installed;

    public FakeInstalledPrinterProvider(params string[] installed) => _installed = installed;

    /// <summary>لو true، أي اسم بيتحلّ كأنه مثبت (السلوك الافتراضي).</summary>
    public bool ResolveAnyName { get; init; } = true;

    public IReadOnlyList<string> GetInstalledPrinters() => _installed;

    public string? Resolve(string? configuredName)
    {
        if (string.IsNullOrWhiteSpace(configuredName))
        {
            return null;
        }

        var name = configuredName.Trim();
        if (ResolveAnyName)
        {
            return name;
        }

        return _installed.FirstOrDefault(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));
    }
}
