using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Expenses;

public sealed record ExpenseDto(
    Guid Id,
    string ExpenseTypeName,
    DateTime ExpenseDate,
    decimal Amount,
    string? Description,
    string? ReceiptNumber);

public sealed record CreateExpenseCommand(
    Guid ExpenseTypeId,
    DateTime ExpenseDate,
    decimal Amount,
    string? Description,
    string? ReceiptNumber,
    Guid? CashierShiftId,
    Guid? CreatedByUserId)
    : IRequest<Result<ExpenseDto>>;

public sealed class CreateExpenseCommandValidator : AbstractValidator<CreateExpenseCommand>
{
    public CreateExpenseCommandValidator()
    {
        RuleFor(x => x.ExpenseTypeId).NotEmpty().WithMessage("نوع المصروف مطلوب.");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("قيمة المصروف يجب أن تكون أكبر من صفر.");
    }
}

public sealed class CreateExpenseCommandHandler(
    IRepository<Expense> expenses,
    IRepository<ExpenseType> expenseTypes,
    IUnitOfWork unitOfWork,
    IPostingService postingService,
    IAccountDefaultsService accountDefaults,
    ICurrentUser currentUser)
    : IRequestHandler<CreateExpenseCommand, Result<ExpenseDto>>
{
    public async Task<Result<ExpenseDto>> Handle(CreateExpenseCommand request, CancellationToken ct)
    {
        // حد الكاشير ٥٠٠ جنيه للسجل الواحد — الملك والمدير من غير حد.
        if (currentUser.Role == UserRole.Cashier
            && CleverSys.Domain.Rules.ExpenseLimitRules.IsOverCashierLimit(request.Amount))
        {
            return Result<ExpenseDto>.Failure(
                CleverSys.Domain.Rules.ExpenseLimitRules.CashierLimitMessage(request.Amount));
        }

        var expenseType = await expenseTypes.Query()
            .AsNoTracking()
            .Where(t => t.Id == request.ExpenseTypeId)
            .Select(t => new { t.Id, t.AccountId })
            .FirstOrDefaultAsync(ct);

        if (expenseType is null)
        {
            return Result<ExpenseDto>.Failure("نوع المصروف غير موجود.");
        }

        var expense = Expense.Create(
            request.ExpenseTypeId,
            request.ExpenseDate,
            request.Amount,
            request.Description,
            request.ReceiptNumber,
            request.CashierShiftId,
            request.CreatedByUserId);

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            expenses.Add(expense);

            // الترحيل المحاسبي التلقائي: Dr حساب المصروف → Cr النقدية
            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<ExpenseDto>.Failure(defaultsResult.Error!);
            }

            var da = defaultsResult.Value!;
            var expenseAccountId = expenseType.AccountId ?? da.ExpenseId;
            var postingLines = new List<PostingLine>
            {
                new(expenseAccountId, expense.Amount, 0, "من حـ/ المصروفات"),
                new(da.CashId, 0, expense.Amount, "إلى حـ/ الخزينة"),
            };

            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                JournalType.Expense,
                request.ExpenseDate,
                $"مصروف بتاريخ {request.ExpenseDate:yyyy-MM-dd}" + (string.IsNullOrWhiteSpace(request.ReceiptNumber) ? "" : $" - إيصال {request.ReceiptNumber}"),
                request.CreatedByUserId,
                postingLines,
                PostingSourceType.Expense,
                expense.Id,
                request.ReceiptNumber), ct);

            if (!posting.IsSuccess)
            {
                return Result<ExpenseDto>.Failure(posting.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<ExpenseDto>.Failure(ex.Message);
        }

        var dto = await expenses.Query()
            .AsNoTracking()
            .Where(e => e.Id == expense.Id)
            .Select(e => new ExpenseDto(
                e.Id,
                e.ExpenseType!.Name,
                e.ExpenseDate,
                e.Amount,
                e.Description,
                e.ReceiptNumber))
            .FirstAsync(ct);

        return Result<ExpenseDto>.Success(dto);
    }
}