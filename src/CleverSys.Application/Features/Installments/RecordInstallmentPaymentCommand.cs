using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Installments;

public sealed record RecordInstallmentPaymentCommand(
    Guid PlanId,
    int Sequence,
    decimal Amount,
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    string? Notes = null)
    : IRequest<Result<InstallmentPlanDto>>;

public sealed class RecordInstallmentPaymentCommandValidator : AbstractValidator<RecordInstallmentPaymentCommand>
{
    public RecordInstallmentPaymentCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Sequence).GreaterThan(0).WithMessage("رقم القسط غير صالح.");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("الدفعة يجب أن تكون أكبر من صفر.");
    }
}

public sealed class RecordInstallmentPaymentCommandHandler(
    IRepository<InstallmentPlan> plans,
    IRepository<CustomerPayment> payments,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    INumberGenerator numberGenerator,
    IPostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<RecordInstallmentPaymentCommand, Result<InstallmentPlanDto>>
{
    public async Task<Result<InstallmentPlanDto>> Handle(RecordInstallmentPaymentCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<InstallmentPlanDto>.Failure("يجب تسجيل الدخول أولاً قبل تسجيل سداد قسط.");
        }

        var plan = await plans.Query()
            .Include(p => p.SalesInvoice).ThenInclude(i => i.Customer)
            .Include(p => p.Installments)
            .Where(p => p.Id == request.PlanId && !p.IsDeleted)
            .FirstOrDefaultAsync(ct);

        if (plan is null)
        {
            return Result<InstallmentPlanDto>.Failure("خطة التقسيط غير موجودة.");
        }

        if (plan.IsCompleted)
        {
            return Result<InstallmentPlanDto>.Failure("الخطة مكتملة السداد بالفعل.");
        }

        var installment = plan.Installments.FirstOrDefault(i => i.Sequence == request.Sequence);
        if (installment is null)
        {
            return Result<InstallmentPlanDto>.Failure("القسط غير موجود.");
        }

        if (installment.IsPaid)
        {
            return Result<InstallmentPlanDto>.Failure("القسط مسدَّد بالكامل بالفعل.");
        }

        var remaining = installment.Amount - installment.PaidAmount;
        if (request.Amount > remaining)
        {
            return Result<InstallmentPlanDto>.Failure($"الدفعة تتجاوز المتبقي من القسط ({remaining:N2} ج.م.).");
        }

        var invoice = plan.SalesInvoice;
        if (invoice is null || invoice.CustomerId is null)
        {
            return Result<InstallmentPlanDto>.Failure("الفواتير المتعلقة بالخطة غير مكتملة — لا يمكن تسجيل السداد.");
        }

        Guid? cashierShiftId = null;
        if (request.PaymentMethod == PaymentMethod.Cash)
        {
            var openShift = await shifts.Query()
                .Where(s => !s.IsDeleted
                            && s.UserId == currentUser.UserId.Value
                            && s.Status == ShiftStatus.Open)
                .OrderByDescending(s => s.OpenedAt)
                .FirstOrDefaultAsync(ct);

            if (openShift is null)
            {
                return Result<InstallmentPlanDto>.Failure("لا توجد وردية مفتوحة — افتح وردية أولاً قبل تسجيل سداد نقدي.");
            }

            cashierShiftId = openShift.Id;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            plan.RegisterInstallmentPayment(request.Sequence, request.Amount);
            invoice.RecordPayment(request.Amount);

            var paymentNumber = await numberGenerator.NextAsync(NumberSeries.CustomerPayment, ct);
            var payment = CustomerPayment.Create(
                paymentNumber,
                invoice.CustomerId.Value,
                DateTime.Now,
                request.Amount,
                request.PaymentMethod,
                CustomerPaymentAllocationMode.OnInvoice,
                cashierShiftId,
                request.Notes);

            payment.AddAllocation(CustomerPaymentAllocation.Create(
                payment.Id,
                invoice.Id,
                request.Amount));

            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<InstallmentPlanDto>.Failure(defaultsResult.Error!);
            }

            var da = defaultsResult.Value!;
            var receiptAccount = request.PaymentMethod == PaymentMethod.Cash ? da.CashId : da.BankId;

            var postingLines = new List<PostingLine>
            {
                new(receiptAccount, request.Amount, 0m, "من حـ/ الخزينة (سداد قسط)"),
                new(da.ReceivableId, 0m, request.Amount, "إلى حـ/ ذمم العملاء", CustomerId: invoice.CustomerId),
            };

            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                JournalType.CashReceipts,
                DateTime.Now,
                $"سند قبض رقم {paymentNumber} - سداد قسط",
                currentUser.UserId,
                postingLines,
                PostingSourceType.CustomerPayment,
                payment.Id,
                paymentNumber), ct);

            if (!posting.IsSuccess)
            {
                return Result<InstallmentPlanDto>.Failure(posting.Error!);
            }

            payment.SetJournalEntry(posting.Value);

            payments.Add(payment);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<InstallmentPlanDto>.Failure(ex.Message);
        }

        var updated = await plans.Query()
            .AsNoTracking()
            .Include(p => p.SalesInvoice).ThenInclude(i => i.Customer)
            .Include(p => p.Installments)
            .FirstAsync(p => p.Id == request.PlanId, ct);

        return Result<InstallmentPlanDto>.Success(
            InstallmentMapper.ToDto(updated, updated.SalesInvoice?.Customer?.Name, updated.SalesInvoice?.Number));
    }
}