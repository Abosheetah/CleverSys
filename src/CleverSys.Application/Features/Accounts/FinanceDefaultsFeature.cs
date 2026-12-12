using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Accounts;

public sealed record FinanceDefaultsDto(
    Guid? CashId,
    Guid? BankId,
    Guid? ReceivableId,
    Guid? PayableId,
    Guid? RevenueId,
    Guid? CogsId,
    Guid? InventoryId,
    Guid? ExpenseId,
    Guid? WriteOffId,
    Guid? OutputTaxId,
    Guid? SalesReturnsId,
    Guid? OpeningBalanceId = null);

public sealed record GetFinanceDefaultsQuery()
    : IRequest<Result<FinanceDefaultsDto>>;

public sealed class GetFinanceDefaultsQueryHandler(IRepository<FinanceDefault> defaults)
    : IRequestHandler<GetFinanceDefaultsQuery, Result<FinanceDefaultsDto>>
{
    public async Task<Result<FinanceDefaultsDto>> Handle(GetFinanceDefaultsQuery request, CancellationToken ct)
    {
        var d = await defaults.Query().AsNoTracking().FirstOrDefaultAsync(ct);

        if (d is null)
        {
            return Result<FinanceDefaultsDto>.Success(new FinanceDefaultsDto(null, null, null, null, null, null, null, null, null, null, null, null));
        }

        return Result<FinanceDefaultsDto>.Success(new FinanceDefaultsDto(
            d.CashAccountId,
            d.BankAccountId,
            d.ReceivableAccountId,
            d.PayableAccountId,
            d.RevenueAccountId,
            d.CogsAccountId,
            d.InventoryAccountId,
            d.ExpenseAccountId,
            d.WriteOffAccountId,
            d.OutputTaxAccountId,
            d.SalesReturnsAccountId,
            d.OpeningBalanceAccountId));
    }
}

public sealed record UpdateFinanceDefaultsCommand(
    Guid? CashId,
    Guid? BankId,
    Guid? ReceivableId,
    Guid? PayableId,
    Guid? RevenueId,
    Guid? CogsId,
    Guid? InventoryId,
    Guid? ExpenseId,
    Guid? WriteOffId,
    Guid? OutputTaxId,
    Guid? SalesReturnsId,
    Guid? OpeningBalanceId = null)
    : IRequest<Result<FinanceDefaultsDto>>;

public sealed class UpdateFinanceDefaultsCommandHandler(
    IRepository<FinanceDefault> defaults,
    IRepository<Account> accounts,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateFinanceDefaultsCommand, Result<FinanceDefaultsDto>>
{
    public async Task<Result<FinanceDefaultsDto>> Handle(UpdateFinanceDefaultsCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<FinanceDefaultsDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        // الأرصدة الافتتاحية طرفها دائن في قيد المخزون، فلازم حساب حقوق ملكية أو خصوم —
        // مش حساب مصروف أو إيراد أو أصل، وإلا القيد يطلع بمعنى محاسبي غلط.
        if (request.OpeningBalanceId.HasValue)
        {
            var opening = await accounts.Query()
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == request.OpeningBalanceId.Value && !a.IsDeleted, ct);

            if (opening is null)
            {
                return Result<FinanceDefaultsDto>.Failure("حساب الأرصدة الافتتاحية المختار غير موجود.");
            }

            if (opening.AccountType is not (AccountType.Equity or AccountType.Liability))
            {
                return Result<FinanceDefaultsDto>.Failure(
                    "حساب الأرصدة الافتتاحية لازم يكون من نوع حقوق ملكية أو خصوم.");
            }
        }

        FinanceDefault d = await defaults.Query().FirstOrDefaultAsync(ct)
            ?? defaults.Add(FinanceDefault.Create(
                request.CashId,
                request.BankId,
                request.ReceivableId,
                request.PayableId,
                request.RevenueId,
                request.CogsId,
                request.InventoryId,
                request.ExpenseId,
                request.WriteOffId,
                request.OutputTaxId,
                request.SalesReturnsId,
                request.OpeningBalanceId));

        if (d.Id != Guid.Empty)
        {
            d.Update(
                request.CashId,
                request.BankId,
                request.ReceivableId,
                request.PayableId,
                request.RevenueId,
                request.CogsId,
                request.InventoryId,
                request.ExpenseId,
                request.WriteOffId,
                request.OutputTaxId,
                request.SalesReturnsId,
                request.OpeningBalanceId);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<FinanceDefaultsDto>.Success(new FinanceDefaultsDto(
            d.CashAccountId,
            d.BankAccountId,
            d.ReceivableAccountId,
            d.PayableAccountId,
            d.RevenueAccountId,
            d.CogsAccountId,
            d.InventoryAccountId,
            d.ExpenseAccountId,
            d.WriteOffAccountId,
            d.OutputTaxAccountId,
            d.SalesReturnsAccountId,
            d.OpeningBalanceAccountId));
    }
}

