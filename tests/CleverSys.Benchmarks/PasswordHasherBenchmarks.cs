using BenchmarkDotNet.Attributes;
using CleverSys.Infrastructure.Services;

namespace CleverSys.Benchmarks;

/// <summary>قياس تكلفة تجزئة/تحقق كلمات المرور (PBKDF2 100k) — حاسم لسرعة تسجيل الدخول.</summary>
[MemoryDiagnoser]
public class PasswordHasherBenchmarks
{
    private readonly Pbkdf2PasswordHasher _hasher = new();
    private string _hash = string.Empty;

    [GlobalSetup]
    public void Setup() => _hash = _hasher.Hash("admin-password-123");

    [Benchmark]
    public string Hash() => _hasher.Hash("admin-password-123");

    [Benchmark]
    public bool Verify() => _hasher.Verify("admin-password-123", _hash);
}