using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// شاشة المبيعات المباشرة على موبايل صاحب المحل: يشوف البيعة وهي بتحصل.
/// قراءة بس — الأرقام بتتحسب من فواتير البيع المسجلة، مفيش أي كتابة هنا.
/// </summary>
public static class SaleLiveEndpoints
{
    /// <summary>أقصى عدد فواتير في القايمة — الشاشة بتعرض آخر شوية وبس.</summary>
    private const int MaxRecent = 50;

    public static IEndpointRouteBuilder MapSaleLiveEndpoints(this IEndpointRouteBuilder app)
    {
        // التقارير صلاحية صاحب المحل/المدير — الكاشير مش بيشوف أرقام المحل.
        var live = app.MapGroup("/api/sale/live")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Reports));

        live.MapGet("/", async (
            int? limit,
            IRepository<SalesInvoice> invoices,
            IRepository<User> users,
            CancellationToken ct) =>
        {
            var take = limit is > 0 and <= MaxRecent ? limit.Value : 20;
            var dayStart = DateTime.Today;
            var tomorrow = dayStart.AddDays(1);

            var todayQuery = invoices.Query()
                .AsNoTracking()
                .Where(i => !i.IsDeleted &&
                            i.Status == InvoiceStatus.Posted &&
                            i.InvoiceDate >= dayStart &&
                            i.InvoiceDate < tomorrow);

            var totals = await todayQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Count = g.Count(),
                    Total = g.Sum(i => i.Total),
                    Cash = g.Sum(i => i.PaymentType == PaymentType.Cash ? i.Total : 0m),
                    Credit = g.Sum(i => i.PaymentType != PaymentType.Cash ? i.Total : 0m),
                    Returned = g.Sum(i => i.ReturnedAmount),
                })
                .FirstOrDefaultAsync(ct);

            var recent = await todayQuery
                .OrderByDescending(i => i.InvoiceDate)
                .Take(take)
                .Select(i => new
                {
                    i.Id,
                    i.Number,
                    i.InvoiceDate,
                    CustomerName = i.Customer != null ? i.Customer.Name : null,
                    i.CreatedByUserId,
                    WarehouseName = i.Warehouse != null ? i.Warehouse.Name : string.Empty,
                    i.PaymentType,
                    i.Total,
                    i.ReturnedAmount,
                })
                .ToListAsync(ct);

            var userIds = recent
                .Where(r => r.CreatedByUserId.HasValue)
                .Select(r => r.CreatedByUserId!.Value)
                .Distinct()
                .ToList();

            var cashierNames = userIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await users.Query()
                    .AsNoTracking()
                    .Where(u => userIds.Contains(u.Id))
                    .Select(u => new { u.Id, u.Username })
                    .ToDictionaryAsync(u => u.Id, u => u.Username ?? string.Empty, ct);

            var count = totals?.Count ?? 0;
            var total = totals?.Total ?? 0m;

            return Results.Ok(new ApiSaleLiveDto(
                DateTime.Now,
                dayStart,
                count,
                total,
                totals?.Cash ?? 0m,
                totals?.Credit ?? 0m,
                totals?.Returned ?? 0m,
                count == 0 ? 0m : Math.Round(total / count, 2, MidpointRounding.AwayFromZero),
                recent.Select(r => new ApiSaleLiveInvoiceDto(
                    r.Id,
                    r.Number,
                    r.InvoiceDate,
                    r.CustomerName,
                    r.CreatedByUserId.HasValue
                        ? cashierNames.GetValueOrDefault(r.CreatedByUserId.Value, string.Empty)
                        : string.Empty,
                    r.WarehouseName,
                    r.PaymentType.ToString(),
                    r.Total,
                    r.ReturnedAmount)).ToList()));
        });

        return app;
    }
}
