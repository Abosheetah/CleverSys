using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Installments;

public sealed record InstallmentDueReportItemDto(
    Guid PlanId,
    Guid SalesInvoiceId,
    string InvoiceNumber,
    string? CustomerName,
    string? CustomerMobile,
    int Sequence,
    DateTime DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal Remaining,
    string Status);

public sealed record InstallmentDueReportDto(
    List<InstallmentDueReportItemDto> Items,
    int Count,
    decimal TotalDue);

public sealed record GetInstallmentDueReportQuery(DateTime From, DateTime To)
    : IRequest<Result<InstallmentDueReportDto>>;

public sealed class GetInstallmentDueReportQueryValidator : AbstractValidator<GetInstallmentDueReportQuery>
{
    public GetInstallmentDueReportQueryValidator()
    {
        RuleFor(x => x.From).Must(d => d != default).WithMessage("حدد تاريخ البداية.");
        RuleFor(x => x.To).Must(d => d != default).WithMessage("حدد تاريخ النهاية.");
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("تاريخ النهاية لا يمكن أن يسبق تاريخ البداية.");
    }
}

public sealed class GetInstallmentDueReportQueryHandler(IRepository<InstallmentPlan> plans)
    : IRequestHandler<GetInstallmentDueReportQuery, Result<InstallmentDueReportDto>>
{
    public async Task<Result<InstallmentDueReportDto>> Handle(GetInstallmentDueReportQuery request, CancellationToken ct)
    {
        var from = request.From.Date;
        var toInclusive = request.To.Date.AddDays(1);
        var today = DateTime.Today;

        var activePlans = await plans.Query()
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .Include(p => p.SalesInvoice).ThenInclude(i => i.Customer)
            .Include(p => p.Installments)
            .ToListAsync(ct);

        var items = activePlans
            .Where(p => p.SalesInvoice != null)
            .SelectMany(p => p.Installments
                .Where(i => !i.IsPaid && i.DueDate >= from && i.DueDate < toInclusive)
                .Select(i => new InstallmentDueReportItemDto(
                    p.Id,
                    p.SalesInvoiceId,
                    p.SalesInvoice!.Number ?? string.Empty,
                    p.SalesInvoice.Customer?.Name,
                    p.SalesInvoice.Customer?.Contact?.Mobile,
                    i.Sequence,
                    i.DueDate,
                    i.Amount,
                    i.PaidAmount,
                    i.Amount - i.PaidAmount,
                    i.DueDate < today ? "متأخر" : "مستحق")))
            .OrderBy(x => x.DueDate)
            .ToList();

        return Result<InstallmentDueReportDto>.Success(new InstallmentDueReportDto(
            items,
            items.Count,
            items.Sum(x => x.Remaining)));
    }
}