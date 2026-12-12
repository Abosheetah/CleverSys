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
/// التكلفة بتتحسب بمتوسط تكلفة الصنف الحالي، والكميات بالوحدة الأساسية.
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
    IRepository<SalesInvoiceItem> salesItems)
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

        var rows = lines
            .GroupBy(x => new { x.ItemId, x.Code, x.Name, x.UnitName })
            .Select(g =>
            {
                var quantity = g.Sum(x => x.BaseQuantity);
                var revenue = g.Sum(x => (x.FinalPrice * x.Quantity) - x.DiscountAmount);
                var cost = g.Sum(x => x.BaseQuantity * x.AverageCost);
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

