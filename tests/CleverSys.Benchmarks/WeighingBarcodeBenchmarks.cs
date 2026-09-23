using BenchmarkDotNet.Attributes;
using CleverSys.Domain.Common;

namespace CleverSys.Benchmarks;

/// <summary>قياس كفاءة بناء وتحليل باركود الأوزان (EAN-13) — مسار ساخن في نقطة البيع.</summary>
[MemoryDiagnoser]
public class WeighingBarcodeBenchmarks
{
    private string? _valid;

    [GlobalSetup]
    public void Setup() => _valid = WeighingBarcode.Build("24", "12345", 12.75m);

    [Benchmark]
    public string Build() => WeighingBarcode.Build("24", "12345", 12.75m);

    [Benchmark]
    public string BuildBody() => WeighingBarcode.BuildBody("24", "12345", 12.75m);

    [Benchmark]
    public bool TryParse() =>
        WeighingBarcode.TryParse(_valid, "24", out _, out _);

    [Benchmark]
    public int CheckDigit() => WeighingBarcode.CheckDigit("2412345001275");
}