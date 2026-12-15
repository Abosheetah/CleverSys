using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

/// <summary>
/// صف في تقرير ربح الأصناف — صنف واحد خلال الفترة:
/// إجمالي البيع، المرتجعات في نفس الفترة، والصافي بعد المرتجعات.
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
    decimal MarginPercent,
    decimal ReturnsQuantity,
    decimal ReturnsRevenue,
    decimal ReturnsCost,
    decimal NetRevenue,
    decimal NetCost,
    decimal NetProfit,
    decimal NetMarginPercent);

/// <summary>
/// ربح الأصناف خلال فترة — إجمالي البيع والمرتجعات والصافي بعد المرتجعات.
/// التكلفة بتتحسب من حركات التكلفة المسجلة وقت البيع نفسه (FIFO/FEFO)،
/// مش من متوسط تكلفة الصنف الحالي، عشان تقرير شهر قديم ما يتغيرش لما يشتري بسعر جديد.
/// المرتجعات بتتخصم من الإيراد والتكلفة مع بعض في الفترة اللي رجعت فيها،
/// وبتتعرض في أعمدة لوحدها عشان الإجمالي يفضل ظاهر.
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
    decimal TotalReturnsQuantity,
    decimal TotalReturnsRevenue,
    decimal TotalReturnsCost,
    decimal TotalReturnsProfit,
    decimal TotalNetRevenue,
    decimal TotalNetCost,
    decimal TotalNetProfit,
    decimal OverallNetMarginPercent,
    List<ItemProfitRowDto> Rows);

public sealed record GetItemProfitReportQuery(DateOnly From, DateOnly To, Guid? MainCategoryId = null)
    : IRequest<Result<ItemProfitReportDto>>;

public sealed class GetItemProfitReportQueryHandler(
    IRepository<SalesInvoiceItem> salesItems,
    IRepository<InventoryCostConsumption> costMovements,
    IRepository<SalesReturnItem> returnItems)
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

        // حركات التكلفة في الفترة: البيع (SalesIssue) والمرتجع (SalesReturn بكمية سالبة على نفس سطر البيع).
        var costRows = await costMovements.Query()
            .AsNoTracking()
            .Where(c => (c.SourceType == "SalesIssue" || c.SourceType == "SalesReturn")
                        && c.ConsumedAt >= from
                        && c.ConsumedAt < toExclusive)
            .Select(c => new { c.SourceLineId, c.ItemId, c.SourceType, Cost = c.Quantity * c.UnitCost })
            .ToListAsync(ct);

        var costByLine = costRows
            .Where(c => c.SourceType == "SalesIssue" && c.SourceLineId != null)
            .GroupBy(x => x.SourceLineId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Cost));

        // المرتجع مسجل بكمية سالبة، فتكلفته المرتجعة = سالب مجموع التكلفة.
        var returnsCostByItem = costRows
            .Where(c => c.SourceType == "SalesReturn")
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => -g.Sum(x => x.Cost));

        // مرتجعات الفترة بسطرها وصنفها — عشان الصنف اللي رجع بس في الفترة يظهر كمان.
        var returnLines = await returnItems.Query()
            .AsNoTracking()
            .Where(x => x.SalesReturn != null
                        && !x.SalesReturn.IsDeleted
                        && x.SalesReturn.ReturnDate >= from
                        && x.SalesReturn.ReturnDate < toExclusive)
            .Select(x => new
            {
                x.ItemId,
                x.Item.Code,
                x.Item.Name,
                UnitName = x.ItemUnit.UnitOfMeasure.Name,
                BaseQuantity = x.Quantity * x.ItemUnit.ConversionFactor,
                x.LineTotal,
                x.Item.MainCategoryId
            })
            .Where(x => request.MainCategoryId == null || x.MainCategoryId == request.MainCategoryId)
            .ToListAsync(ct);

        var salesByItem = lines.GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.ToList());
        var returnsByItem = returnLines.GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.ToList());

        var rows = new List<ItemProfitRowDto>();
        foreach (var itemId in salesByItem.Keys.Union(returnsByItem.Keys))
        {
            var sales = salesByItem.TryGetValue(itemId, out var soldLines) ? soldLines : null;
            var returns = returnsByItem.TryGetValue(itemId, out var returnedLines) ? returnedLines : null;

            var quantity = sales?.Sum(x => x.BaseQuantity) ?? 0m;
            var revenue = sales?.Sum(x => (x.FinalPrice * x.Quantity) - x.DiscountAmount) ?? 0m;
            var cost = sales?.Sum(x => costByLine.TryGetValue(x.Id, out var recorded)
                ? recorded
                : x.BaseQuantity * x.AverageCost) ?? 0m;

            var returnsQuantity = returns?.Sum(x => x.BaseQuantity) ?? 0m;
            var returnsRevenue = returns?.Sum(x => x.LineTotal) ?? 0m;
            var returnsCost = returnsCostByItem.TryGetValue(itemId, out var itemReturnsCost) ? itemReturnsCost : 0m;

            var profit = revenue - cost;
            var netRevenue = revenue - returnsRevenue;
            var netCost = cost - returnsCost;
            var netProfit = netRevenue - netCost;

            var code = sales is { Count: > 0 } ? sales[0].Code : returns![0].Code;
            var name = sales is { Count: > 0 } ? sales[0].Name : returns![0].Name;
            var unitName = sales is { Count: > 0 } ? sales[0].UnitName : returns![0].UnitName;

            rows.Add(new ItemProfitRowDto(
                itemId,
                code,
                name,
                unitName,
                quantity,
                revenue,
                cost,
                profit,
                Margin(profit, revenue),
                returnsQuantity,
                returnsRevenue,
                returnsCost,
                netRevenue,
                netCost,
                netProfit,
                Margin(netProfit, netRevenue)));
        }

        var ordered = rows.OrderByDescending(r => r.NetProfit).ToList();

        var totalRevenue = ordered.Sum(r => r.Revenue);
        var totalCost = ordered.Sum(r => r.Cost);
        var totalProfit = totalRevenue - totalCost;
        var totalReturnsQuantity = ordered.Sum(r => r.ReturnsQuantity);
        var totalReturnsRevenue = ordered.Sum(r => r.ReturnsRevenue);
        var totalReturnsCost = ordered.Sum(r => r.ReturnsCost);
        var totalNetRevenue = ordered.Sum(r => r.NetRevenue);
        var totalNetCost = ordered.Sum(r => r.NetCost);
        var totalNetProfit = totalNetRevenue - totalNetCost;

        return Result<ItemProfitReportDto>.Success(new ItemProfitReportDto(
            DateTime.Now,
            request.From,
            request.To,
            totalRevenue,
            totalCost,
            totalProfit,
            Margin(totalProfit, totalRevenue),
            totalReturnsQuantity,
            totalReturnsRevenue,
            totalReturnsCost,
            totalReturnsRevenue - totalReturnsCost,
            totalNetRevenue,
            totalNetCost,
            totalNetProfit,
            Margin(totalNetProfit, totalNetRevenue),
            ordered));
    }

    private static decimal Margin(decimal profit, decimal revenue)
        => revenue > 0m
            ? Math.Round(profit / revenue * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;
}
