using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.PurchaseReturns;

public sealed record PurchaseInvoiceForReturnItemDto(
    Guid PurchaseInvoiceItemId,
    Guid ItemId,
    string? ItemName,
    string? UnitName,
    decimal Quantity,
    decimal ReturnableQuantity,
    decimal UnitCost,
    decimal LineTotal);

public sealed record PurchaseInvoiceForReturnDto(
    Guid InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDate,
    string? SupplierName,
    string? WarehouseName,
    decimal Total,
    decimal ReturnedAmount,
    decimal RemainingToReturn,
    List<PurchaseInvoiceForReturnItemDto> Items);

public sealed record GetPurchaseInvoiceForReturnQuery(Guid InvoiceId)
    : IRequest<Result<PurchaseInvoiceForReturnDto>>;

public sealed class GetPurchaseInvoiceForReturnQueryHandler(
    IRepository<PurchaseInvoice> invoices,
    IRepository<PurchaseReturn> returns)
    : IRequestHandler<GetPurchaseInvoiceForReturnQuery, Result<PurchaseInvoiceForReturnDto>>
{
    public async Task<Result<PurchaseInvoiceForReturnDto>> Handle(GetPurchaseInvoiceForReturnQuery request, CancellationToken ct)
    {
        var invoice = await invoices.Query()
            .AsNoTracking()
            .Include(i => i.Supplier)
            .Include(i => i.Warehouse)
            .Include(i => i.Items).ThenInclude(it => it.Item)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => i.Id == request.InvoiceId)
            .FirstOrDefaultAsync(ct);

        if (invoice is null)
        {
            return Result<PurchaseInvoiceForReturnDto>.Failure("الفاتورة غير موجودة.");
        }

        var previouslyReturned = await (
                from ri in returns.Query()
                    .SelectMany(r => r.Items)
                where ri.PurchaseReturn!.PurchaseInvoiceId == invoice.Id
                group ri by ri.PurchaseInvoiceItemId into g
                select new { PurchaseInvoiceItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);

        var returnedLookup = previouslyReturned.ToDictionary(p => p.PurchaseInvoiceItemId, p => p.Quantity);

        var items = invoice.Items.Select(x =>
        {
            var already = returnedLookup.GetValueOrDefault(x.Id, 0m);
            return new PurchaseInvoiceForReturnItemDto(
                x.Id,
                x.ItemId,
                x.Item.Name,
                x.ItemUnit.UnitOfMeasure.Name,
                x.Quantity,
                Math.Max(0m, x.Quantity - already),
                x.UnitCost,
                x.LineTotal);
        }).ToList();

        var dto = new PurchaseInvoiceForReturnDto(
            invoice.Id,
            invoice.Number,
            invoice.InvoiceDate,
            invoice.Supplier != null ? invoice.Supplier.Name : null,
            invoice.Warehouse != null ? invoice.Warehouse.Name : null,
            invoice.Total,
            invoice.ReturnedAmount,
            Math.Max(0m, invoice.Total - invoice.ReturnedAmount),
            items);

        return Result<PurchaseInvoiceForReturnDto>.Success(dto);
    }
}

public sealed record PurchaseReturnListItemDto(
    Guid Id,
    string Number,
    DateTime ReturnDate,
    Guid PurchaseInvoiceId,
    string? InvoiceNumber,
    string? SupplierName,
    decimal Total);

public sealed record ListPurchaseReturnsQuery()
    : IRequest<Result<IReadOnlyList<PurchaseReturnListItemDto>>>;

public sealed class ListPurchaseReturnsQueryHandler(IRepository<PurchaseReturn> returns)
    : IRequestHandler<ListPurchaseReturnsQuery, Result<IReadOnlyList<PurchaseReturnListItemDto>>>
{
    public async Task<Result<IReadOnlyList<PurchaseReturnListItemDto>>> Handle(ListPurchaseReturnsQuery request, CancellationToken ct)
    {
        var items = await returns.Query()
            .AsNoTracking()
            .OrderByDescending(r => r.ReturnDate)
            .Select(r => new PurchaseReturnListItemDto(
                r.Id,
                r.Number,
                r.ReturnDate,
                r.PurchaseInvoiceId,
                r.PurchaseInvoice != null ? r.PurchaseInvoice.Number : null,
                r.Supplier != null ? r.Supplier.Name : null,
                r.Total))
            .ToListAsync(ct);

        return Result<IReadOnlyList<PurchaseReturnListItemDto>>.Success(items);
    }
}