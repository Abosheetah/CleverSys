using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Mobile;

public sealed record TopSellingItemDto(
    Guid ItemId,
    string Code,
    string Name,
    decimal Quantity,
    decimal Revenue);

public sealed record GetTopSellingItemsQuery(int Days = 30, int Limit = 10)
    : IRequest<Result<List<TopSellingItemDto>>>;

public sealed class GetTopSellingItemsQueryHandler(IRepository<SalesInvoiceItem> salesItems)
    : IRequestHandler<GetTopSellingItemsQuery, Result<List<TopSellingItemDto>>>
{
    public async Task<Result<List<TopSellingItemDto>>> Handle(GetTopSellingItemsQuery request, CancellationToken ct)
    {
        var days = request.Days <= 0 ? 30 : Math.Min(request.Days, 365);
        var limit = request.Limit <= 0 ? 10 : Math.Min(request.Limit, 100);
        var from = DateTime.Today.AddDays(-(days - 1));

        var rows = await salesItems.Query()
            .AsNoTracking()
            .Where(it => it.Invoice.Status == InvoiceStatus.Posted
                && !it.Invoice.IsDeleted
                && it.Invoice.InvoiceDate >= from)
            .Select(it => new
            {
                it.ItemId,
                it.Item.Code,
                it.Item.Name,
                it.Quantity,
                Revenue = (it.FinalPrice * it.Quantity) - it.DiscountAmount
            })
            .ToListAsync(ct);

        var result = rows
            .GroupBy(r => new { r.ItemId, r.Code, r.Name })
            .Select(g => new TopSellingItemDto(
                g.Key.ItemId,
                g.Key.Code,
                g.Key.Name,
                g.Sum(x => x.Quantity),
                g.Sum(x => x.Revenue)))
            .OrderByDescending(x => x.Revenue)
            .Take(limit)
            .ToList();

        return Result<List<TopSellingItemDto>>.Success(result);
    }
}
