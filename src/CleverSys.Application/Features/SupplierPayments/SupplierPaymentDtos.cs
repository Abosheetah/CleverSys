using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SupplierPayments;

public sealed record CreateSupplierPaymentCommand(
    Guid SupplierId,
    DateTime PaymentDate,
    decimal Amount,
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    SupplierPaymentAllocationMode Mode = SupplierPaymentAllocationMode.OnAccount,
    string? Notes = null,
    List<CreateSupplierPaymentAllocationRequest>? Allocations = null)
    : IRequest<Result<SupplierPaymentDto>>;

public sealed record CreateSupplierPaymentAllocationRequest(
    Guid PurchaseInvoiceId,
    decimal Amount);

public sealed record SupplierPaymentDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string? SupplierName,
    DateTime PaymentDate,
    decimal Amount,
    PaymentMethod PaymentMethod,
    PaymentStatus Status,
    SupplierPaymentAllocationMode Mode,
    decimal AllocatedTotal,
    decimal UnallocatedAmount,
    string? Notes);

public sealed record SupplierPaymentListItemDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string? SupplierName,
    DateTime PaymentDate,
    decimal Amount,
    PaymentMethod PaymentMethod,
    PaymentStatus Status,
    SupplierPaymentAllocationMode Mode,
    decimal AllocatedTotal,
    decimal UnallocatedAmount,
    string? CreatedBy = null,
    bool IsFromMobile = false);

public sealed record ListSupplierPaymentsQuery(
    Guid? SupplierId = null,
    int Page = 1,
    int PageSize = 50)
    : IRequest<Result<PagedResult<SupplierPaymentListItemDto>>>;

public sealed record OpenPurchaseInvoiceDto(
    Guid InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDate,
    decimal RemainingAmount);

public sealed record GetOpenPurchaseInvoicesQuery(Guid SupplierId)
    : IRequest<Result<IReadOnlyList<OpenPurchaseInvoiceDto>>>;

public sealed class GetOpenPurchaseInvoicesQueryHandler(IRepository<PurchaseInvoice> invoices)
    : IRequestHandler<GetOpenPurchaseInvoicesQuery, Result<IReadOnlyList<OpenPurchaseInvoiceDto>>>
{
    public async Task<Result<IReadOnlyList<OpenPurchaseInvoiceDto>>> Handle(GetOpenPurchaseInvoicesQuery request, CancellationToken ct)
    {
        var openInvoices = await invoices.Query()
            .Where(i => i.SupplierId == request.SupplierId && i.Status == InvoiceStatus.Posted
                        && i.Total - i.PaidAmount - i.ReturnedAmount > 0)
            .OrderBy(i => i.InvoiceDate)
            .Select(i => new OpenPurchaseInvoiceDto(i.Id, i.Number, i.InvoiceDate, i.Total - i.PaidAmount - i.ReturnedAmount))
            .ToListAsync(ct);

        return Result<IReadOnlyList<OpenPurchaseInvoiceDto>>.Success(openInvoices);
    }
}
