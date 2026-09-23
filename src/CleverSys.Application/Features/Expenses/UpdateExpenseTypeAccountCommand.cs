using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Expenses;

public sealed record UpdateExpenseTypeAccountCommand(
    Guid ExpenseTypeId,
    Guid? AccountId)
    : IRequest<Result<Guid>>;

public sealed class UpdateExpenseTypeAccountCommandHandler(
    IRepository<ExpenseType> expenseTypes,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateExpenseTypeAccountCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(UpdateExpenseTypeAccountCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<Guid>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var type = await expenseTypes.Query()
            .FirstOrDefaultAsync(t => t.Id == request.ExpenseTypeId, ct);

        if (type is null)
        {
            return Result<Guid>.Failure("نوع المصروف غير موجود.");
        }

        type.SetAccount(request.AccountId);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<Guid>.Success(type.Id);
    }
}