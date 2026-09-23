using System.Runtime.CompilerServices;

namespace CleverSys.Application.Common.Behaviors;

/// <summary>
/// بوابة تسلسل داخل الـ Scope الواحد — تمنع تنفيذ أكثر من MediatR Send بالتوازي
/// على نفس AppDbContext المشترك (Blazor يبدأ OnInitializedAsync لمكونات عدة معاً).
/// إعادة الدخول (Send متداخل في نفس التدفق المنطقي) تمر دون انتظار لتجنّب الجمود.
/// </summary>
public sealed class ScopedRequestGate
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly AsyncLocal<bool> _acquired = new();

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
    {
        if (_acquired.Value)
        {
            return await action();
        }

        await _gate.WaitAsync();

        _acquired.Value = true;
        try
        {
            return await action();
        }
        finally
        {
            _acquired.Value = false;
            _gate.Release();
        }
    }
}