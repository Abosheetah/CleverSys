using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Accounting;

/// <summary>
/// الحارس الموحّد لفترة الإقفال المحاسبية — كل قيد يُرحَّل في النظام يمر من هنا،
/// فلا فحص مكرر في معالج أمر ولا مسار يفلت من الفحص.
/// </summary>
public interface IAccountingPeriodGuard
{
    /// <summary>يرفض الترحيل إذا كان التاريخ واقعاً في الفترة المُقفلة أو قبلها.</summary>
    Task<Result> EnsurePostingAllowedAsync(DateTime postingDate, CancellationToken ct = default);
}

public sealed class AccountingPeriodGuard(IRepository<AccountingPeriodSetting> periods)
    : IAccountingPeriodGuard
{
    public async Task<Result> EnsurePostingAllowedAsync(DateTime postingDate, CancellationToken ct = default)
    {
        var setting = await periods.Query()
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (setting is null)
        {
            return Result.Success();
        }

        try
        {
            setting.EnsurePostingAllowed(postingDate);
            return Result.Success();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(ex.Message);
        }
    }
}
