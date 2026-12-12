using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

/// <summary>
/// صف في تقرير الصلاحية — دفعة واحدة (لوط) بتاريخ انتهاء.
/// </summary>
public sealed record ExpiryRowDto(
    Guid ItemId,
    string Code,
    string Name,
    string? LotNumber,
    DateOnly ExpiryDate,
    int DaysLeft,
    decimal RemainingQuantity,
    decimal UnitCost,
    decimal StockValue,
    bool IsExpired);

/// <summary>
/// تقرير الصلاحية: الدفعات اللي لسه ليها رصيد، المنتهية واللي هتنتهي خلال المدة المختارة.
/// </summary>
public sealed record ExpiryReportDto(
    DateTime GeneratedOn,
    int WithinDays,
    decimal ExpiredValue,
    int ExpiredCount,
    decimal ExpiringValue,
    int ExpiringCount,
    List<ExpiryRowDto> Rows);

public sealed record GetExpiryReportQuery(int WithinDays = 30, Guid? MainCategoryId = null, int Top = 200)
    : IRequest<Result<ExpiryReportDto>>;

public sealed class GetExpiryReportQueryHandler(
    IRepository<InventoryCostLayer> layers,
    IRepository<Item> items)
    : IRequestHandler<GetExpiryReportQuery, Result<ExpiryReportDto>>
{
    public async Task<Result<ExpiryReportDto>> Handle(GetExpiryReportQuery request, CancellationToken ct)
    {
        if (request.WithinDays <= 0)
        {
            return Result<ExpiryReportDto>.Failure("المدة يجب أن تكون أكبر من صفر يوم.");
        }

        var top = request.Top <= 0 ? 200 : Math.Min(request.Top, 1000);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var limit = today.AddDays(request.WithinDays);

        var categoryItems = request.MainCategoryId is null
            ? null
            : await items.Query()
                .AsNoTracking()
                .Where(i => i.MainCategoryId == request.MainCategoryId || i.SubCategoryId == request.MainCategoryId)
                .Select(i => i.Id)
                .ToListAsync(ct);

        var query = layers.Query()
            .AsNoTracking()
            .Where(l => l.RemainingQuantity > 0m && l.ExpiryDate != null);

        if (categoryItems is not null)
        {
            query = query.Where(l => categoryItems.Contains(l.ItemId));
        }

        // المنتهية واللي هتنتهي خلال المدة المختارة.
        var raw = await query
            .Where(l => l.ExpiryDate <= limit)
            .Select(l => new
            {
                l.ItemId,
                l.Item!.Code,
                l.Item.Name,
                l.LotNumber,
                ExpiryDate = l.ExpiryDate!.Value,
                l.RemainingQuantity,
                l.UnitCost
            })
            .OrderBy(x => x.ExpiryDate)
            .ThenBy(x => x.Name)
            .Take(top)
            .ToListAsync(ct);

        var rows = raw
            .Select(x =>
            {
                var daysLeft = x.ExpiryDate.DayNumber - today.DayNumber;
                var value = Math.Round(x.RemainingQuantity * x.UnitCost, 4, MidpointRounding.AwayFromZero);

                return new ExpiryRowDto(
                    x.ItemId,
                    x.Code,
                    x.Name,
                    x.LotNumber,
                    x.ExpiryDate,
                    daysLeft,
                    x.RemainingQuantity,
                    x.UnitCost,
                    value,
                    daysLeft < 0);
            })
            .ToList();

        var expired = rows.Where(r => r.IsExpired).ToList();
        var expiring = rows.Where(r => !r.IsExpired).ToList();

        return Result<ExpiryReportDto>.Success(new ExpiryReportDto(
            DateTime.Now,
            request.WithinDays,
            Math.Round(expired.Sum(r => r.StockValue), 4, MidpointRounding.AwayFromZero),
            expired.Count,
            Math.Round(expiring.Sum(r => r.StockValue), 4, MidpointRounding.AwayFromZero),
            expiring.Count,
            rows));
    }
}
