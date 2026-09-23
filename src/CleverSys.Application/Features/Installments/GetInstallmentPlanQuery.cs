using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Installments;

public sealed record GetInstallmentPlanQuery(Guid? PlanId = null, Guid? SalesInvoiceId = null)
    : IRequest<Result<InstallmentPlanDto>>;

public sealed class GetInstallmentPlanQueryHandler(IRepository<InstallmentPlan> plans)
    : IRequestHandler<GetInstallmentPlanQuery, Result<InstallmentPlanDto>>
{
    public async Task<Result<InstallmentPlanDto>> Handle(GetInstallmentPlanQuery request, CancellationToken ct)
    {
        var query = plans.Query()
            .AsNoTracking()
            .Include(p => p.SalesInvoice).ThenInclude(i => i.Customer)
            .Include(p => p.Installments)
            .Where(p => !p.IsDeleted);

        if (request.PlanId.HasValue)
        {
            query = query.Where(p => p.Id == request.PlanId.Value);
        }
        else if (request.SalesInvoiceId.HasValue)
        {
            query = query.Where(p => p.SalesInvoiceId == request.SalesInvoiceId.Value);
        }
        else
        {
            return Result<InstallmentPlanDto>.Failure("يجب تحديد الخطة أو الفاتورة.");
        }

        var plan = await query.FirstOrDefaultAsync(ct);

        if (plan is null)
        {
            return Result<InstallmentPlanDto>.Failure("خطة التقسيط غير موجودة.");
        }

        var customerName = plan.SalesInvoice?.Customer?.Name;

        return Result<InstallmentPlanDto>.Success(
            InstallmentMapper.ToDto(plan, customerName, plan.SalesInvoice?.Number));
    }
}