using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Accounting;

/// <summary>
/// الحسابات الافتراضية المقرر استخدامها في الترحيل التلقائي.
/// </summary>
public sealed record AccountDefaults(
    Guid CashId,
    Guid BankId,
    Guid ReceivableId,
    Guid PayableId,
    Guid RevenueId,
    Guid CogsId,
    Guid InventoryId,
    Guid ExpenseId,
    Guid WriteOffId,
    Guid? OutputTaxId = null,
    Guid? SalesReturnsId = null,
    Guid? OpeningBalanceId = null);

/// <summary>
/// يوفر الحسابات الافتراضية من إعدادات النظام — بديلاً عن أكواد الحسابات المثبتة في الكود.
/// </summary>
public interface IAccountDefaultsService
{
    Task<Result<AccountDefaults>> GetAsync(CancellationToken ct = default);
}

public sealed class AccountDefaultsService(IRepository<FinanceDefault> defaults)
    : IAccountDefaultsService
{
    public async Task<Result<AccountDefaults>> GetAsync(CancellationToken ct = default)
    {
        var d = await defaults.Query().AsNoTracking().FirstOrDefaultAsync(ct);

        if (d is null)
        {
            return Result<AccountDefaults>.Failure("لم يتم إعداد الحسابات الافتراضية بعد — أعد تشغيل النظام لإنشائها أو اضبطها من الإعدادات.");
        }

        var required = new (Guid? Id, string Name)[]
        {
            (d.CashAccountId, "النقدية"),
            (d.BankAccountId, "البنوك"),
            (d.ReceivableAccountId, "ذمم العملاء"),
            (d.PayableAccountId, "ذمم الموردين"),
            (d.RevenueAccountId, "المبيعات"),
            (d.CogsAccountId, "تكلفة المبيعات"),
            (d.InventoryAccountId, "المخزون"),
            (d.ExpenseAccountId, "المصروفات"),
            (d.WriteOffAccountId, "فروق السداد"),
        };

        var missing = required.Where(r => !r.Id.HasValue).Select(r => r.Name).ToList();
        if (missing.Count > 0)
        {
            return Result<AccountDefaults>.Failure($"الحسابات الافتراضية غير مكتملة — ضع في حسبانك: {string.Join("، ", missing)}.");
        }

        return Result<AccountDefaults>.Success(new AccountDefaults(
            d.CashAccountId!.Value,
            d.BankAccountId!.Value,
            d.ReceivableAccountId!.Value,
            d.PayableAccountId!.Value,
            d.RevenueAccountId!.Value,
            d.CogsAccountId!.Value,
            d.InventoryAccountId!.Value,
            d.ExpenseAccountId!.Value,
            d.WriteOffAccountId!.Value,
            d.OutputTaxAccountId,
            d.SalesReturnsAccountId,
            d.OpeningBalanceAccountId));
    }
}
