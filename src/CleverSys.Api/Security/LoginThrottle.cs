using System.Collections.Concurrent;

namespace CleverSys.Api.Security;

/// <summary>
/// حد بسيط لمحاولات الدخول الفاشلة — 5 محاولات كل 5 دقايق لكل اسم مستخدم + IP.
/// في الذاكرة بس (سيرفر واحد على جهاز المحل)، ومش بيعتمد على أي باكدج خارجية.
/// </summary>
public sealed class LoginThrottle
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (int Count, DateTime FirstFailureUtc)> _failures = new();

    public bool IsBlocked(string key)
    {
        if (!_failures.TryGetValue(key, out var entry))
        {
            return false;
        }

        if (DateTime.UtcNow - entry.FirstFailureUtc > Window)
        {
            _failures.TryRemove(key, out _);
            return false;
        }

        return entry.Count >= MaxFailures;
    }

    public void RegisterFailure(string key)
    {
        _failures.AddOrUpdate(
            key,
            _ => (1, DateTime.UtcNow),
            (_, existing) => DateTime.UtcNow - existing.FirstFailureUtc > Window
                ? (1, DateTime.UtcNow)
                : (existing.Count + 1, existing.FirstFailureUtc));
    }

    public void Reset(string key) => _failures.TryRemove(key, out _);
}
