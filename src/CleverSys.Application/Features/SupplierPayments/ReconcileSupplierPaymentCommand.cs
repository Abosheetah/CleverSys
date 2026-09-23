using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleverSys.Shared;

namespace CleverSys.Application.Features.SupplierPayments;

public record ReconcileSupplierPaymentCommand : IRequest<Result>
{
    public Guid PaymentId { get; init; }
    public Guid PurchaseInvoiceId { get; init; }
    public decimal AmountToAllocate { get; init; }
}

public class ReconcileSupplierPaymentCommandHandler : IRequestHandler<ReconcileSupplierPaymentCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;

    public ReconcileSupplierPaymentCommandHandler(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(ReconcileSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await _unitOfWork.Repository<SupplierPayment>().GetByIdAsync(request.PaymentId);
        if (payment == null) return Result.Failure("سند الصرف غير موجود.");

        var unallocatedAmount = payment.Amount - payment.AllocatedTotal;
        if (unallocatedAmount <= 0) return Result.Failure("لا يوجد مبالغ غير مخصصة في هذا السند.");
        if (request.AmountToAllocate > unallocatedAmount) return Result.Failure("المبلغ المطلوب تخصيصه يتجاوز المبلغ المتاح في السند.");

        var invoice = await _unitOfWork.Repository<PurchaseInvoice>().GetByIdAsync(request.PurchaseInvoiceId);
        if (invoice == null) return Result.Failure("فاتورة المشتريات غير موجودة.");

        var alreadyAllocated = await _unitOfWork.Repository<SupplierPaymentAllocation>().Query()
            .Where(a => a.PurchaseInvoiceId == request.PurchaseInvoiceId)
            .SumAsync(a => a.AllocatedAmount, cancellationToken);

        var remainingInvoiceAmount = invoice.Total - alreadyAllocated;
        if (remainingInvoiceAmount <= 0) return Result.Failure("هذه الفاتورة مسددة بالكامل بالفعل.");

        var finalAllocationAmount = Math.Min(request.AmountToAllocate, remainingInvoiceAmount);

        var allocation = SupplierPaymentAllocation.Create(
            payment.Id,
            invoice.Id,
            finalAllocationAmount);

        payment.AddAllocation(allocation);
        await _unitOfWork.Repository<SupplierPaymentAllocation>().AddAsync(allocation, cancellationToken);

        invoice.UpdatePaymentState(alreadyAllocated + finalAllocationAmount);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public class ReconcileSupplierPaymentValidator : AbstractValidator<ReconcileSupplierPaymentCommand>
{
    public ReconcileSupplierPaymentValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.PurchaseInvoiceId).NotEmpty();
        RuleFor(x => x.AmountToAllocate).GreaterThan(0);
    }
}
