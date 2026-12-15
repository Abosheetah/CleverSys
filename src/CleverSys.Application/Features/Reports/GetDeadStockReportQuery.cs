using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

/// <summary>
/// صف في تقرير الركود — صنف واحد برصيده وقيمته وآخر بيع له.
/// </summary>
public sealed record DeadStockRowDto(
    Guid ItemId,
    string Code,
    string Name,
    string? CategoryName,
    decimal QuantityOnHand,
    decimal UnitCost,
    decimal StockValue,
    DateTime? LastSoldAt,
    int? DaysSinceLastSale,
    bool IsDead,
    bool IsSlow);

/// <summary>
/// تقرير الركود: الأصناف اللي ليها رصيد ومش بتتحرك خلال الفترة المختارة،
/// والبطيئة اللي مبيعاتها أقل من 20% من رصيدها. القيمة = الرصيد × التكلفة.
/// </summary>
public sealed record DeadStockReportDto(
    DateTime GeneratedOn,
    int PeriodDays,
    decimal TotalStockValue,
    decimal DeadValue,
    decimal SlowValue,
    int DeadCount,
    int SlowCount,
    List<DeadStockRowDto> Rows);

public sealed record GetDeadStockReportQuery(
    int PeriodDays = 90,
    Guid? MainCategoryId = null,
    int Top = 50)
    : IRequest<Result<DeadStockReportDto>>;

public sealed class GetDeadStockReportQueryHandler(
    IRepository<Item> items,
    IRepository<SalesInvoiceItem> salesItems)
    : IRequestHandler<GetDeadStockReportQuery, Result<DeadStockReportDto>>
{
    public async Task<Result<DeadStockReportDto>> Handle(GetDeadStockReportQuery request, CancellationToken ct)
    {
        if (request.PeriodDays <= 0)
        {
            return Result<DeadStockReportDto>.Failure("الفترة يجب أن تكون أكبر من صفر يوم.");
        }

        var top = request.Top <= 0 ? 50 : Math.Min(request.Top, 500);
        var periodStart = DateTime.Today.AddDays(-request.PeriodDays);

        // مبيعات كل صنف: آخر بيع في أي وقت + الكمية المباعة خلال الفترة.
        // بنقرأ سطور البيع بأعمدة بسيطة والتجميع في الذاكرة — أأمن للترجمة على EF.
        var salesRows = await salesItems.Query()
            .AsNoTracking()
            .Where(line => !line.Invoice.IsDeleted && line.Invoice.Status == InvoiceStatus.Posted)
            .Select(line => new
            {
                line.ItemId,
                line.Invoice.InvoiceDate,
                BaseQuantity = line.Quantity * line.ItemUnit.ConversionFactor
            })
            .ToListAsync(ct);

        var sales = salesRows
            .GroupBy(x => x.ItemId)
            .Select(g => new
            {
                ItemId = g.Key,
                LastSoldAt = g.Max(x => x.InvoiceDate),
                SoldInPeriod = g.Where(x => x.InvoiceDate >= periodStart).Sum(x => x.BaseQuantity)
            })
            .ToList();

        var salesLookup = sales.ToDictionary(s => s.ItemId);

        var stockRows = await items.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.IsActive && i.Stocks.Sum(s => s.Quantity) > 0m)
            .Select(i => new
            {
                i.Id,
                i.Code,
                i.Name,
                CategoryName = i.MainCategory != null ? i.MainCategory.Name : null,
                i.MainCategoryId,
                Quantity = i.Stocks.Sum(s => s.Quantity),
                i.AverageCost,
                i.PurchaseUnitCost
            })
            .Where(x => request.MainCategoryId == null || x.MainCategoryId == request.MainCategoryId)
            .ToListAsync(ct);

        var today = DateTime.Today;
        var rows = new List<DeadStockRowDto>();
        var totalStockValue = 0m;

        foreach (var stock in stockRows)
        {
            var unitCost = stock.AverageCost > 0m ? stock.AverageCost : stock.PurchaseUnitCost;
            var value = Math.Round(stock.Quantity * unitCost, 4, MidpointRounding.AwayFromZero);
            totalStockValue += value;

            salesLookup.TryGetValue(stock.Id, out var sale);
            var soldInPeriod = sale?.SoldInPeriod ?? 0m;
            var lastSoldAt = sale?.LastSoldAt;
            var isDead = soldInPeriod <= 0m;
            var isSlow = !isDead && soldInPeriod < stock.Quantity * 0.2m;

            if (!isDead && !isSlow)
            {
                continue;
            }

            rows.Add(new DeadStockRowDto(
                stock.Id,
                stock.Code,
                stock.Name,
                stock.CategoryName,
                stock.Quantity,
                Math.Round(unitCost, 4, MidpointRounding.AwayFromZero),
                value,
                lastSoldAt,
                lastSoldAt.HasValue ? (today - lastSoldAt.Value.Date).Days : null,
                isDead,
                isSlow));
        }

        var orderedRows = rows
            .OrderByDescending(r => r.StockValue)
            .ThenBy(r => r.Name)
            .Take(top)
            .ToList();

        return Result<DeadStockReportDto>.Success(new DeadStockReportDto(
            DateTime.Now,
            request.PeriodDays,
            Math.Round(totalStockValue, 4, MidpointRounding.AwayFromZero),
            Math.Round(orderedRows.Where(r => r.IsDead).Sum(r => r.StockValue), 4, MidpointRounding.AwayFromZero),
            Math.Round(orderedRows.Where(r => r.IsSlow).Sum(r => r.StockValue), 4, MidpointRounding.AwayFromZero),
            orderedRows.Count(r => r.IsDead),
            orderedRows.Count(r => r.IsSlow),
            orderedRows));
    }
}

