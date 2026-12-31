using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SupplierPayments;

public sealed class CreateSupplierPaymentCommandValidator : AbstractValidator<CreateSupplierPaymentCommand>
{
    public CreateSupplierPaymentCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.PaymentDate).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Allocations).Null().When(x => x.Mode == SupplierPaymentAllocationMode.OnAccount);
        RuleFor(x => x.Allocations).NotEmpty().When(x => x.Mode == SupplierPaymentAllocationMode.OnInvoice)
            .WithMessage("يجب تحديد فاتورة واحدة على الأقل في وضع السداد المرتبط.");
        RuleFor(x => x.Allocations)
            .Must((cmd, allocs) => cmd.Mode != SupplierPaymentAllocationMode.OnInvoice || allocs == null || allocs.Sum(a => a.Amount) <= cmd.Amount)
            .WithMessage("إجمالي مبالغ التخصيص يجب ألا يتجاوز مبلغ السند.");
    }
}

public sealed class CreateSupplierPaymentCommandHandler(
    IRepository<SupplierPayment> payments,
    IRepository<Supplier> suppliers,
    IRepository<PurchaseInvoice> invoices,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<CreateSupplierPaymentCommand, Result<SupplierPaymentDto>>
{
    public async Task<Result<SupplierPaymentDto>> Handle(CreateSupplierPaymentCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SupplierPaymentDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var supplier = await suppliers.Query()
            .FirstOrDefaultAsync(s => s.Id == request.SupplierId && !s.IsDeleted, ct);
        if (supplier is null) return Result<SupplierPaymentDto>.Failure("المورد غير موجود.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var number = await numberGenerator.NextAsync(NumberSeries.SupplierPayment, ct);
            var payment = SupplierPayment.Create(
                number,
                request.SupplierId,
                request.PaymentDate,
                request.Amount,
                request.PaymentMethod,
                request.Mode,
                request.Notes);

            decimal totalAllocated = 0;
            if (request.Mode == SupplierPaymentAllocationMode.OnInvoice && request.Allocations is not null)
            {
                foreach (var allocReq in request.Allocations)
                {
                    var invoice = await invoices.Query()
                        .FirstOrDefaultAsync(i => i.Id == allocReq.PurchaseInvoiceId && i.Status == InvoiceStatus.Posted, ct);
                    if (invoice is null)
                        return Result<SupplierPaymentDto>.Failure($"الفاتورة {allocReq.PurchaseInvoiceId} غير موجودة أو غير مرحلة.");

                    if (allocReq.Amount > invoice.RemainingAmount)
                        return Result<SupplierPaymentDto>.Failure($"المبلغ المخصص يتجاوز المتبقي للفاتورة {invoice.Number}.");

                    payment.AddAllocation(SupplierPaymentAllocation.Create(payment.Id, invoice.Id, allocReq.Amount));
                    invoice.UpdatePaymentState(invoice.PaidAmount + allocReq.Amount);
                    totalAllocated += allocReq.Amount;
                }
            }

            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<SupplierPaymentDto>.Failure(defaultsResult.Error!);
            }

            var da = defaultsResult.Value!;
            var paymentAccount = request.PaymentMethod == PaymentMethod.Cash ? da.CashId : da.BankId;

            var postingLines = new List<PostingLine>
            {
                new(da.PayableId, request.Amount, 0m, "من حـ/ ذمم الموردين", SupplierId: supplier.Id),
                new(paymentAccount, 0m, request.Amount, "إلى حـ/ الخزينة"),
            };

            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                JournalType.CashPayments,
                request.PaymentDate,
                $"سند صرف رقم {number} - {supplier.Name}",
                currentUser.UserId,
                postingLines,
                PostingSourceType.SupplierPayment,
                payment.Id,
                number), ct);

            if (!posting.IsSuccess)
            {
                return Result<SupplierPaymentDto>.Failure(posting.Error!);
            }

            payment.SetJournalEntry(posting.Value);
            payment.Post();

            payments.Add(payment);

            payment.AttachToShift(await ShiftLink.OpenShiftIdAsync(shifts, currentUser, ct));
                        await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<SupplierPaymentDto>.Success(MapToDto(payment, supplier.Name));
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SupplierPaymentDto>.Failure(ex.Message);
        }
    }

    private static SupplierPaymentDto MapToDto(SupplierPayment payment, string? supplierName) => new(
        payment.Id, payment.Number, payment.SupplierId, supplierName, payment.PaymentDate, payment.Amount,
        payment.PaymentMethod, payment.Status, payment.Mode, payment.AllocatedTotal,
        payment.Amount - payment.AllocatedTotal, payment.Notes);
}
