using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Mobile;

/// <summary>
/// صف في شاشة «قرب يخلص» — الكمية إجمالي كل المخازن، والحالة:
/// out = خلص فعلاً، low = تحت حد الخطر.
/// </summary>
public sealed record LowStockItemDto(
    Guid ItemId,
    string Code,
    string Name,
    string UnitName,
    decimal Quantity,
    decimal DangerQuantity,
    decimal SellingPrice,
    string Status);

public sealed record GetLowStockItemsQuery(int Limit = 50) : IRequest<Result<List<LowStockItemDto>>>;

public sealed class GetLowStockItemsQueryHandler(IRepository<Item> items)
    : IRequestHandler<GetLowStockItemsQuery, Result<List<LowStockItemDto>>>
{
    public async Task<Result<List<LowStockItemDto>>> Handle(GetLowStockItemsQuery request, CancellationToken ct)
    {
        var limit = request.Limit <= 0 ? 50 : Math.Min(request.Limit, 500);

        // نفس أسلوب تقرير الجرد: بنقرأ الأصناف مع أرصدتها وبنجمّع في الذاكرة
        // عشان الاستعلام يفضل قابل للترجمة على كل إصدارات EF.
        var list = await items.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.IsActive)
            .Include(i => i.Stocks)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .ToListAsync(ct);

        var rows = list
            .Select(i => new
            {
                Item = i,
                Quantity = i.Stocks.Sum(s => s.Quantity),
                Danger = i.Stocks.Sum(s => s.DangerQuantity),
                UnitName = i.Units.FirstOrDefault(u => u.ConversionFactor == 1m)?.UnitOfMeasure?.Name ?? string.Empty
            })
            // الصنف اللي حد الخطر بتاعه صفر ومش ناقص مبيظهرش، عشان الشاشة تفضل مفيدة
            // حتى لو المحل مش ضابط حدود خطر لكل صنف.
            .Where(x => x.Quantity <= 0m || (x.Danger > 0m && x.Quantity <= x.Danger))
            .OrderBy(x => x.Quantity)
            .ThenBy(x => x.Item.Name)
            .Take(limit)
            .Select(x => new LowStockItemDto(
                x.Item.Id,
                x.Item.Code,
                x.Item.Name,
                x.UnitName,
                x.Quantity,
                x.Danger,
                x.Item.FinalSellingPrice ?? x.Item.DefaultSellingPrice,
                x.Quantity <= 0m ? "out" : "low"))
            .ToList();

        return Result<List<LowStockItemDto>>.Success(rows);
    }
}
