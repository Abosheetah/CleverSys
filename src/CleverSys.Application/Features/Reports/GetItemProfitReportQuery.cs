using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

/// <summary>
/// صف في تقرير ربح الأصناف — صنف واحد خلال الفترة.
/// </summary>
public sealed record ItemProfitRowDto(
    Guid ItemId,
    string Code,
    string Name,
    string UnitName,
    decimal QuantitySold,
    decimal Revenue,
    decimal Cost,
    decimal Profit,
    decimal MarginPercent);

/// <summary>
/// ربح الأصناف خلال فترة — الإيراد والتكلفة والربح والهامش لكل صنف.
/// التكلفة بتتحسب من حركات التكلفة المسجلة وقت البيع نفسه (FIFO/FEFO)،
/// مش من متوسط تكلفة الصنف الحالي، عشان تقرير شهر قديم ما يتغيرش لما يشتري بسعر جديد.
/// السطور اللي مالهاش حركة تكلفة (فواتير قبل ميزة التكلفة) بتاخد متوسط الصنف كاحتياطي.
/// </summary>
public sealed record ItemProfitReportDto(
    DateTime GeneratedOn,
    DateOnly From,
    DateOnly To,
    decimal TotalRevenue,
    decimal TotalCost,
    decimal TotalProfit,
    decimal OverallMarginPercent,
    List<ItemProfitRowDto> Rows);

public sealed record GetItemProfitReportQuery(DateOnly From, DateOnly To, Guid? MainCategoryId = null)
    : IRequest<Result<ItemProfitReportDto>>;

public sealed class GetItemProfitReportQueryHandler(
    IRepository<SalesInvoiceItem> salesItems,
    IRepository<InventoryCostConsumption> costMovements)
    : IRequestHandler<GetItemProfitReportQuery, Result<ItemProfitReportDto>>
{
    public async Task<Result<ItemProfitReportDto>> Handle(GetItemProfitReportQuery request, CancellationToken ct)
    {
        if (request.To < request.From)
        {
            return Result<ItemProfitReportDto>.Failure("تاريخ النهاية لا يمكن أن يسبق تاريخ البداية.");
        }

        var from = request.From.ToDateTime(TimeOnly.MinValue);
        var toExclusive = request.To.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // سطور البيع من مجموعتها مباشرة — من غير SelectMany ولا خصائص محسوبة جوه الإسقاط.
        var lines = await salesItems.Query()
            .AsNoTracking()
            .Where(line => !line.Invoice.IsDeleted
                        && line.Invoice.Status == InvoiceStatus.Posted
                        && line.Invoice.InvoiceDate >= from
                        && line.Invoice.InvoiceDate < toExclusive)
            .Select(line => new
            {
                line.Id,
                line.ItemId,
                line.Item.Code,
                line.Item.Name,
                UnitName = line.ItemUnit.UnitOfMeasure.Name,
                BaseQuantity = line.Quantity * line.ItemUnit.ConversionFactor,
                line.FinalPrice,
                line.Quantity,
                line.DiscountAmount,
                line.Item.AverageCost,
                line.Item.MainCategoryId
            })
            .Where(x => request.MainCategoryId == null || x.MainCategoryId == request.MainCategoryId)
            .ToListAsync(ct);

        // تكلفة البند = تكلفة الكميات اللي خرجت من طبقات المخزون وقت البيع.
        // بناخد حركات البيع الأصلية بس (SalesIssue) — المرتجعات بتتعامل في تقريرها
        // وقيدها المحاسبي، فالتقرير ده إيراده وتكلفته الاتنين إجمالي البيع.
        var soldCosts = await costMovements.Query()
            .AsNoTracking()
            .Where(c => c.SourceType == "SalesIssue"
                        && c.SourceLineId != null
                        && c.ConsumedAt >= from
                        && c.ConsumedAt < toExclusive)
            .Select(c => new { c.SourceLineId, Cost = c.Quantity * c.UnitCost })
            .ToListAsync(ct);

        var costByLine = soldCosts
            .GroupBy(x => x.SourceLineId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Cost));

        var rows = lines
            .GroupBy(x => new { x.ItemId, x.Code, x.Name, x.UnitName })
            .Select(g =>
            {
                var quantity = g.Sum(x => x.BaseQuantity);
                var revenue = g.Sum(x => (x.FinalPrice * x.Quantity) - x.DiscountAmount);
                var cost = g.Sum(x => costByLine.TryGetValue(x.Id, out var recorded)
                    ? recorded
                    : x.BaseQuantity * x.AverageCost);
                var profit = revenue - cost;
                var margin = revenue > 0m
                    ? Math.Round(profit / revenue * 100m, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                return new ItemProfitRowDto(
                    g.Key.ItemId,
                    g.Key.Code,
                    g.Key.Name,
                    g.Key.UnitName,
                    quantity,
                    revenue,
                    cost,
                    profit,
                    margin);
            })
            .OrderByDescending(r => r.Profit)
            .ToList();

        var totalRevenue = rows.Sum(r => r.Revenue);
        var totalCost = rows.Sum(r => r.Cost);
        var totalProfit = totalRevenue - totalCost;

        return Result<ItemProfitReportDto>.Success(new ItemProfitReportDto(
            DateTime.Now,
            request.From,
            request.To,
            totalRevenue,
            totalCost,
            totalProfit,
            totalRevenue > 0m
                ? Math.Round(totalProfit / totalRevenue * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m,
            rows));
    }
}

