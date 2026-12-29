using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

/// <summary>
/// فحص الحدود المرجعية للسند بعد ترحيله — السند مفتوح ومفيش رفض،
/// بس لو تعدّى حد من الحدود المرجعية بيتبعت إشعار للمالك والمدير.
/// </summary>
public sealed record CheckVoucherReferenceLimitsCommand(
    decimal Amount,
    string Kind,
    string VoucherNumber,
    Guid? CustomerId = null) : IRequest<Result<IReadOnlyList<string>>>;

public sealed class CheckVoucherReferenceLimitsCommandHandler(
    IRepository<NotificationSetting> settings,
    IRepository<Notification> notifications,
    IRepository<CustomerPayment> customerPayments,
    IRepository<SupplierPayment> supplierPayments,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CheckVoucherReferenceLimitsCommand, Result<IReadOnlyList<string>>>
{
    public async Task<Result<IReadOnlyList<string>>> Handle(
        CheckVoucherReferenceLimitsCommand request,
        CancellationToken ct)
    {
        if (request.Amount <= 0m)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        var alertEnabled = setting?.VoucherAlertEnabled ?? true;
        if (!alertEnabled)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        var perVoucher = setting?.VoucherPerVoucherReference
            ?? NotificationSetting.DefaultVoucherPerVoucherReference;
        var perEmployee = setting?.VoucherPerEmployeeDailyReference
            ?? NotificationSetting.DefaultVoucherPerEmployeeDailyReference;
        var perBranch = setting?.VoucherPerBranchDailyReference
            ?? NotificationSetting.DefaultVoucherPerBranchDailyReference;

        var today = DateTime.Today;
        var username = currentUser.Username;

        // السند اترحّل خلاص، فالمجاميع هنا شاملة السند الحالي.
        var myCustomerToday = await customerPayments.Query().AsNoTracking()
            .Where(p => !p.IsDeleted && p.PaymentDate >= today && p.PaymentDate < today.AddDays(1)
                        && p.CreatedBy == username)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        var mySupplierToday = await supplierPayments.Query().AsNoTracking()
            .Where(p => !p.IsDeleted && p.PaymentDate >= today && p.PaymentDate < today.AddDays(1)
                        && p.CreatedBy == username)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        var branchCustomerToday = await customerPayments.Query().AsNoTracking()
            .Where(p => !p.IsDeleted && p.PaymentDate >= today && p.PaymentDate < today.AddDays(1))
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        var branchSupplierToday = await supplierPayments.Query().AsNoTracking()
            .Where(p => !p.IsDeleted && p.PaymentDate >= today && p.PaymentDate < today.AddDays(1))
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        var myToday = myCustomerToday + mySupplierToday;
        var branchToday = branchCustomerToday + branchSupplierToday;
        var kindLabel = request.Kind == "payment" ? "سند صرف" : "سند قبض";

        var exceeded = CleverSys.Domain.Rules.VoucherReferenceRules.Evaluate(
            request.Amount,
            kindLabel,
            request.VoucherNumber,
            username ?? string.Empty,
            perVoucher,
            perEmployee,
            perBranch,
            myToday,
            branchToday);

        if (exceeded.Count == 0)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        foreach (var message in exceeded)
        {
            notifications.Add(Notification.Create(
                NotificationKind.VoucherOverReference,
                message,
                DateTime.Today,
                customerId: request.CustomerId));
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<IReadOnlyList<string>>.Success(exceeded);
    }
}
