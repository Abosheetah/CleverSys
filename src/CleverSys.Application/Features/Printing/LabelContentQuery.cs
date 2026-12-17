using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Printing;

/// <summary>دفعة متاحة للصنف: رقمها وصلاحيتها والمتبقي منها في المخزن.</summary>
public sealed record LabelLotDto(string LotNumber, DateOnly? ExpiryDate, decimal RemainingQuantity);

/// <summary>بيانات تُطبع على الملصق: اسم الصنف وسعر البيع والدفعة وصلاحيتها.</summary>
public sealed record LabelContentDto(
    string? Name,
    decimal? Price,
    string? LotNumber,
    DateOnly? ExpiryDate,
    IReadOnlyList<LabelLotDto> AvailableLots);

/// <summary>
/// يحدد محتوى الملصق: الاسم والسعر من الصنف، والدفعة والصلاحية من طبقات التكلفة.
/// الافتراضي أقرب صلاحية (FEFO) — وهو حال الرف — ولو المستخدم اختار دفعة معيّنة تُحترم.
/// </summary>
public sealed record GetLabelContentQuery(Guid EntityId, string EntityType, string? PreferredLotNumber = null)
    : IRequest<Result<LabelContentDto>>;

public sealed class GetLabelContentQueryHandler(
    IRepository<Item> items,
    IRepository<InventoryCostLayer> layers)
    : IRequestHandler<GetLabelContentQuery, Result<LabelContentDto>>
{
    public async Task<Result<LabelContentDto>> Handle(GetLabelContentQuery request, CancellationToken ct)
    {
        var empty = new LabelContentDto(null, null, null, null, []);

        if (request.EntityId == Guid.Empty
            || !string.Equals(request.EntityType, "Item", StringComparison.OrdinalIgnoreCase))
        {
            return Result<LabelContentDto>.Success(empty);
        }

        var item = await items.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.EntityId, ct);

        if (item is null)
        {
            return Result<LabelContentDto>.Failure("الصنف غير موجود — تعذر تجهيز بيانات الملصق.");
        }

        var rows = await layers.Query()
            .AsNoTracking()
            .Where(l => l.ItemId == item.Id
                        && l.RemainingQuantity > 0
                        && l.LotNumber != null
                        && l.LotNumber != "")
            .Select(l => new { l.LotNumber, l.ExpiryDate, l.RemainingQuantity })
            .ToListAsync(ct);

        // التجميع في الذاكرة: نفس الدفعة قد تكون موزّعة على أكتر من طبقة (شحنة مقسومة).
        var available = rows
            .GroupBy(row => row.LotNumber!)
            .Select(group => new LabelLotDto(
                group.Key,
                group.Min(row => row.ExpiryDate),
                group.Sum(row => row.RemainingQuantity)))
            .OrderBy(lot => lot.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(lot => lot.LotNumber, StringComparer.Ordinal)
            .ToList();

        var chosen = !string.IsNullOrWhiteSpace(request.PreferredLotNumber)
            ? available.FirstOrDefault(lot => string.Equals(lot.LotNumber, request.PreferredLotNumber.Trim(), StringComparison.OrdinalIgnoreCase))
            : null;

        chosen ??= available.FirstOrDefault();

        var price = item.FinalSellingPrice ?? item.DefaultSellingPrice;

        return Result<LabelContentDto>.Success(new LabelContentDto(
            item.Name,
            price,
            chosen?.LotNumber,
            chosen?.ExpiryDate,
            available));
    }
}
