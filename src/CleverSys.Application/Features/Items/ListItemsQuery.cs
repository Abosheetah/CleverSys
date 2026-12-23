using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

public sealed record ListItemsQuery(
    string? Search = null,
    Guid? CategoryId = null,
    Guid? BrandId = null,
    bool? BelowDangerOnly = null,
    int Page = 1,
    int PageSize = 50,
    bool IncludeInactive = false)
    : IRequest<Result<PagedResult<ItemListItemDto>>>;

public sealed class ListItemsQueryHandler(IRepository<Item> items)
    : IRequestHandler<ListItemsQuery, Result<PagedResult<ItemListItemDto>>>
{
    public async Task<Result<PagedResult<ItemListItemDto>>> Handle(ListItemsQuery request, CancellationToken ct)
    {
        var query = items.Query()
            .AsNoTracking()
            .Include(i => i.MainCategory)
            .Include(i => i.Brand)
            .Include(i => i.Stocks)
            // من غير Include للباركودات، i.Barcodes بترجع فاضية بعد ToListAsync،
            // فـPrimaryBarcode بتبقى null والقائمة تطبع كود الصنف بدل الباركود.
            .Include(i => i.Barcodes)
            .Where(i => !i.IsDeleted);

        // «موقوف» يعني مش متاح للبيع: الصنف بيختفي من الكاشير وقائمة الأصناف
        // والبحث، إلا لما الشاشة تطلب إظهاره صراحةً (مفتاح «إظهار الموقوف»).
        if (!request.IncludeInactive)
        {
            query = query.Where(i => i.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(i =>
                i.Name.Contains(term)
                || i.Code.Contains(term)
                || i.Barcodes.Any(b => b.Barcode.Contains(term)));
        }

        if (request.CategoryId.HasValue)
        {
            query = query.Where(i => i.MainCategoryId == request.CategoryId || i.SubCategoryId == request.CategoryId);
        }

        if (request.BrandId.HasValue)
        {
            query = query.Where(i => i.BrandId == request.BrandId);
        }

        if (request.BelowDangerOnly == true)
        {
            query = query.Where(i => i.Stocks.Any(s => s.Quantity <= s.DangerQuantity));
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderBy(i => i.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var result = new PagedResult<ItemListItemDto>(
            page.Select(i => new ItemListItemDto(
                i.Id,
                i.Code,
                i.Name,
                i.Barcodes.FirstOrDefault(b => b.IsPrimary)?.Barcode ?? i.Barcodes.FirstOrDefault()?.Barcode,
                i.MainCategory?.Name,
                i.Brand?.Name,
                i.PurchaseUnitCost,
                i.DefaultSellingPrice,
                i.FinalSellingPrice,
                i.Stocks.Sum(s => s.Quantity),
                i.Stocks.Sum(s => s.AvailableQuantity),
                i.Stocks.Count > 0 && i.Stocks.Any(s => s.Quantity <= s.DangerQuantity),
                i.IsWeighed,
                i.IsActive,
                i.AverageCost)).ToList(),
            request.Page,
            request.PageSize,
            totalCount);

        return Result<PagedResult<ItemListItemDto>>.Success(result);
    }
}

