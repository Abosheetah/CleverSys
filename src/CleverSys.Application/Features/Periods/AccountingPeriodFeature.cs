using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Periods;

public sealed record AccountingPeriodDto(DateTime? ClosedThroughDate);

public sealed record GetAccountingPeriodQuery() : IRequest<Result<AccountingPeriodDto>>;

public sealed class GetAccountingPeriodQueryHandler(IRepository<AccountingPeriodSetting> settings)
    : IRequestHandler<GetAccountingPeriodQuery, Result<AccountingPeriodDto>>
{
    public async Task<Result<AccountingPeriodDto>> Handle(GetAccountingPeriodQuery request, CancellationToken ct)
    {
        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        return Result<AccountingPeriodDto>.Success(new AccountingPeriodDto(setting?.ClosedThroughDate));
    }
}

public sealed record UpdateAccountingPeriodCommand(DateTime? ClosedThroughDate)
    : IRequest<Result<AccountingPeriodDto>>;

public sealed class UpdateAccountingPeriodCommandHandler(
    IRepository<AccountingPeriodSetting> settings,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateAccountingPeriodCommand, Result<AccountingPeriodDto>>
{
    public async Task<Result<AccountingPeriodDto>> Handle(UpdateAccountingPeriodCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<AccountingPeriodDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            settings.Add(AccountingPeriodSetting.Create(request.ClosedThroughDate));
        }
        else
        {
            setting.Update(request.ClosedThroughDate);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<AccountingPeriodDto>.Success(new AccountingPeriodDto(request.ClosedThroughDate));
    }
}