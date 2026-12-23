using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.CustomerPayments;

public sealed record CreateCustomerPaymentCommand(
    Guid CustomerId,
    DateTime PaymentDate,
    decimal Amount,
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    CustomerPaymentAllocationMode Mode = CustomerPaymentAllocationMode.OnInvoice,
    Guid? CashierShiftId = null,
    string? Notes = null,
    List<CreatePaymentAllocationRequest> Allocations = null,
    bool AllowWithoutShift = false)
    : IRequest<Result<CustomerPaymentDto>>;

public sealed class CreateCustomerPaymentCommandValidator : AbstractValidator<CreateCustomerPaymentCommand>
{
    public CreateCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.PaymentDate).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Allocations).Empty().When(x => x.Mode == CustomerPaymentAllocationMode.OnAccount);
        RuleFor(x => x.Allocations).NotEmpty().When(x => x.Mode == CustomerPaymentAllocationMode.OnInvoice)
            .WithMessage("يجب تحديد فاتورة واحدة على الأقل في وضع السداد المرتبط.");
    }
}

public sealed class CreateCustomerPaymentCommandHandler(
    IRepository<CustomerPayment> payments,
    IRepository<Customer> customers,
    IRepository<SalesInvoice> invoices,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<CreateCustomerPaymentCommand, Result<CustomerPaymentDto>>
{
    public async Task<Result<CustomerPaymentDto>> Handle(CreateCustomerPaymentCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<CustomerPaymentDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var customer = await customers.Query()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId && !c.IsDeleted, ct);
        if (customer is null) return Result<CustomerPaymentDto>.Failure("العميل غير موجود.");

        if (request.PaymentMethod == PaymentMethod.Cash)
        {
            var openShift = await shifts.Query()
                .Where(s => !s.IsDeleted && s.UserId == currentUser.UserId.Value && s.Status == ShiftStatus.Open)
                .OrderByDescending(s => s.OpenedAt)
                .FirstOrDefaultAsync(ct);
            // مسار الكاشير محتاج وردية مفتوحة زي الأصل.
            // مسار الخلفية (تطبيق الموبايل — أدمن/مدير) بيحصّل على الخزينة من غير وردية،
            // وبيبقى معروف مين سجّله من حقول الـaudit على السند.
            if (openShift is null && !request.AllowWithoutShift)
            {
                return Result<CustomerPaymentDto>.Failure("لا توجد وردية مفتوحة.");
            }

            if (openShift is not null)
            {
                request = request with { CashierShiftId = openShift.Id };
            }
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var number = await numberGenerator.NextAsync(NumberSeries.CustomerPayment, ct);
            var payment = CustomerPayment.Create(
                number,
                request.CustomerId,
                request.PaymentDate,
                request.Amount,
                request.PaymentMethod,
                request.Mode,
                request.CashierShiftId,
                request.Notes);

            decimal totalAllocated = 0;
            if (request.Mode == CustomerPaymentAllocationMode.OnInvoice && request.Allocations is not null)
            {
                foreach (var allocReq in request.Allocations)
                {
                    var invoice = await invoices.Query()
                        .FirstOrDefaultAsync(i => i.Id == allocReq.InvoiceId && i.Status == InvoiceStatus.Posted, ct);
                    if (invoice is null) return Result<CustomerPaymentDto>.Failure($"الفاتورة {allocReq.InvoiceId} غير موجودة أو غير مرحلة.");

                    if (allocReq.Amount > invoice.RemainingAmount)
                        return Result<CustomerPaymentDto>.Failure($"المبلغ المخصص يتجاوز المتبقي للفاتورة {invoice.Number}.");

                    payment.AddAllocation(CustomerPaymentAllocation.Create(payment.Id, invoice.Id, allocReq.Amount));
                    invoice.RecordPayment(allocReq.Amount);
                }
            }

            // Journal Entry Logic (Odoo/Dynamics 365 Pattern)
            // Dr: Cash/Bank, Cr: Accounts Receivable (كامل المبلغ — الجزء غير المخصص
            // يبقى رصيداً دائناً على العميل ويُطابق لاحقاً عبر ReconcileCustomerPaymentCommand،
            // فلا يُرحل أي «فروق سداد» إلى الإيراد عند إنشاء سند بانتظار المطابقة)
            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<CustomerPaymentDto>.Failure(defaultsResult.Error!);
            }

            var da = defaultsResult.Value!;
            var receiptAccount = request.PaymentMethod == PaymentMethod.Cash ? da.CashId : da.BankId;

            var postingLines = new List<PostingLine>
            {
                new(receiptAccount, request.Amount, 0, "من حـ/ الخزينة"),
                new(da.ReceivableId, 0, request.Amount, "إلى حـ/ ذمم العملاء", CustomerId: request.CustomerId),
            };

            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                JournalType.CashReceipts,
                request.PaymentDate,
                $"سند قبض رقم {number} - {customer.Name}",
                currentUser.UserId,
                postingLines,
                PostingSourceType.CustomerPayment,
                payment.Id,
                number), ct);

            if (!posting.IsSuccess)
            {
                return Result<CustomerPaymentDto>.Failure(posting.Error!);
            }

            payment.SetJournalEntry(posting.Value);
            payment.Post();

            payments.Add(payment);

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<CustomerPaymentDto>.Success(MapToDto(payment, customer.Name));
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<CustomerPaymentDto>.Failure(ex.Message);
        }
    }

    private static CustomerPaymentDto MapToDto(CustomerPayment payment, string customerName) => new(
        payment.Id, payment.Number, payment.CustomerId, customerName, payment.PaymentDate, payment.Amount,
        payment.PaymentMethod, payment.Mode, payment.AllocatedTotal, payment.JournalEntryId, payment.Notes,
        payment.Allocations.Select(a => new PaymentAllocationDto(a.Id, "Unknown", a.AllocatedAmount, a.IsReconciled)).ToList());
}

