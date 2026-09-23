using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.CustomerPayments;

/// <summary>
/// مطابقة سند قبض مرتبط (OnInvoice) على فواتير لاحقاً — بعد ترحيله كسند «في انتظار
/// التخصيص». يحدّث المدفوعات على الفواتير ويبقّي القيد المحاسبي (الذي رُحّل بالكامل
/// على ذمم العملاء عند الإنشاء) دون ترحيل مكرر.
/// </summary>
public sealed record ReconcileCustomerPaymentCommand(
    Guid PaymentId,
    List<CreatePaymentAllocationRequest> Allocations)
    : IRequest<Result<CustomerPaymentDto>>;

public sealed class ReconcileCustomerPaymentCommandValidator : AbstractValidator<ReconcileCustomerPaymentCommand>
{
    public ReconcileCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Allocations).NotEmpty().WithMessage("يجب تحديد تخصيص واحد على الأقل.");
        RuleForEach(x => x.Allocations).ChildRules(a =>
        {
            a.RuleFor(x => x.InvoiceId).NotEmpty().WithMessage("الفاتورة مطلوبة.");
            a.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("مبلغ التخصيص يجب أن يكون أكبر من صفر.");
        });
    }
}

public sealed class ReconcileCustomerPaymentCommandHandler(
    IRepository<CustomerPayment> payments,
    IRepository<SalesInvoice> invoices,
    IRepository<CustomerPaymentAllocation> allocations,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<ReconcileCustomerPaymentCommand, Result<CustomerPaymentDto>>
{
    public async Task<Result<CustomerPaymentDto>> Handle(ReconcileCustomerPaymentCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<CustomerPaymentDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var payment = await payments.Query()
            .Include(p => p.Customer)
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, ct);
        if (payment is null)
        {
            return Result<CustomerPaymentDto>.Failure("السند غير موجود.");
        }

        if (payment.Mode != CustomerPaymentAllocationMode.OnInvoice)
        {
            return Result<CustomerPaymentDto>.Failure("هذا السند مسجل 'على الحساب' ولا يمكن تخصيصه.");
        }

        var requestedTotal = request.Allocations.Sum(a => a.Amount);
        if (payment.AllocatedTotal + requestedTotal > payment.Amount)
        {
            return Result<CustomerPaymentDto>.Failure("إجمالي التخصيص يتجاوز مبلغ السند.");
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var allocReq in request.Allocations)
            {
                var invoice = await invoices.Query()
                    .FirstOrDefaultAsync(i => i.Id == allocReq.InvoiceId && i.Status == InvoiceStatus.Posted, ct);
                if (invoice is null)
                {
                    return Result<CustomerPaymentDto>.Failure($"الفاتورة {allocReq.InvoiceId} غير موجودة أو غير مرحلة.");
                }

                var allocation = CustomerPaymentAllocation.Create(payment.Id, invoice.Id, allocReq.Amount, payment.ExchangeRate);
                payment.AddAllocation(allocation);
                allocations.Add(allocation);
                invoice.RecordPayment(allocReq.Amount);
            }

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<CustomerPaymentDto>.Success(MapToDto(payment));
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<CustomerPaymentDto>.Failure(ex.Message);
        }
    }

    private static CustomerPaymentDto MapToDto(CustomerPayment payment)
    {
        var customerName = payment.Customer?.Name ?? payment.Customer?.CompanyName ?? string.Empty;
        return new CustomerPaymentDto(
            payment.Id,
            payment.Number,
            payment.CustomerId,
            customerName,
            payment.PaymentDate,
            payment.Amount,
            payment.PaymentMethod,
            payment.Mode,
            payment.AllocatedTotal,
            payment.JournalEntryId,
            payment.Notes,
            payment.Allocations.Select(a => new PaymentAllocationDto(
                a.Id,
                a.SalesInvoice?.Number ?? "Unknown",
                a.AllocatedAmount,
                a.IsReconciled)).ToList());
    }
}