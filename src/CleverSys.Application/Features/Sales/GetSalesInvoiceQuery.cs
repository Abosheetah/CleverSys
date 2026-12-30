using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Sales;

public sealed record GetSalesInvoiceQuery(Guid Id) : IRequest<Result<SalesInvoiceDto>>;

public sealed class GetSalesInvoiceQueryHandler(IRepository<SalesInvoice> invoices)
    : IRequestHandler<GetSalesInvoiceQuery, Result<SalesInvoiceDto>>
{
    public async Task<Result<SalesInvoiceDto>> Handle(GetSalesInvoiceQuery request, CancellationToken ct)
    {
        var dto = await invoices.Query()
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Warehouse)
            .Include(i => i.Items).ThenInclude(it => it.Item)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => i.Id == request.Id && !i.IsDeleted)
            .Select(i => new SalesInvoiceDto(
                i.Id,
                i.Number,
                i.InvoiceDate,
                i.CustomerId,
                i.Customer != null ? i.Customer.Name : null,
                i.WarehouseId,
                i.Warehouse != null ? i.Warehouse.Name : null,
                i.PaymentType,
                i.Status,
                i.SubTotal,
                i.DiscountAmount,
                i.InvoiceDiscountAmount,
                i.Total,
                i.ReturnedAmount,
                i.PaidAmount,
                i.DebitNoteAmount,
                i.CreditNoteAmount,
                i.RemainingAmount,
                i.Items.Select(x => new SalesInvoiceItemDto(
                    x.Id,
                    x.ItemId,
                    x.Item.Name,
                    x.ItemUnit.UnitOfMeasure.Name,
                    x.Quantity,
                    x.DefaultPrice,
                    x.FinalPrice,
                    x.DiscountAmount,
                    x.LineTotal,
                    x.ScannedBarcode,
                    x.VariantDescription)).ToList()))
            .FirstOrDefaultAsync(ct);

        if (dto is null)
        {
            return Result<SalesInvoiceDto>.Failure("الفاتورة غير موجودة.");
        }

        return Result<SalesInvoiceDto>.Success(dto);
    }
}