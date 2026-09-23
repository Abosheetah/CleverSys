using BenchmarkDotNet.Attributes;
using CleverSys.Shared.Licensing;

namespace CleverSys.Benchmarks;

/// <summary>قياس كفاءة توقيع/تحقق رخصة RSA — يحدث عند تفعيل النسخة بنقرة واحدة.</summary>
[MemoryDiagnoser]
public class LicenseRsaBenchmarks
{
    private string _privatePem = string.Empty;
    private string _publicPem = string.Empty;
    private string _code = string.Empty;

    [GlobalSetup]
    public void Setup()
    {
        (_privatePem, _publicPem) = LicenseRsa.GenerateKeyPairPem();
        _code = LicenseRsa.SignActivationCode("CSL-BENCH", "مؤسسة الاختبار", "REQ-BENCH-01", _privatePem);
    }

    [Benchmark]
    public (string, string) GenerateKeyPair() => LicenseRsa.GenerateKeyPairPem();

    [Benchmark]
    public string Sign() => LicenseRsa.SignActivationCode("CSL-BENCH", "مؤسسة الاختبار", "REQ-BENCH-01", _privatePem);

    [Benchmark]
    public bool Verify() => LicenseRsa.TryVerifyActivationCode(_code, _publicPem, out _);
}