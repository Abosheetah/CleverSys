using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// الصلاحية من الموبايل: قايمة الأصناف اللي قربت تنتهي أو انتهت،
/// وتعديل تاريخ الصلاحية لصنف — التاجر بيسجل التاريخ وقت ما البضاعة توصل.
/// </summary>
public static class ExpiryEndpoints
{
    public static IEndpointRouteBuilder MapExpiryEndpoints(this IEndpointRouteBuilder app)
    {
        var stock = app.MapGroup("/api/stock")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items, SystemPermission.Reports));

        // الأصناف اللي صلاحيتها في النافذة (أو فاتت) — الأقرب الأول.
        stock.MapGet("/expiring", async (
            int? days,
            bool? includeOk,
            IRepository<Item> items,
            CancellationToken ct) =>
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var window = ExpiryIntake.NormalizeWindow(days);
            var limit = today.AddDays(window);

            var rows = await items.Query()
                .AsNoTracking()
                .Where(i => !i.IsDeleted && i.ExpiryDate != null && i.ExpiryDate <= limit)
                .OrderBy(i => i.ExpiryDate)
                .Take(300)
                .Select(i => new
                {
                    i.Id,
                    i.Code,
                    i.Name,
                    i.ProductionDate,
                    i.ExpiryDate,
                    i.IsActive,
                    Available = i.Stocks.Sum(s => s.AvailableQuantity),
                })
                .ToListAsync(ct);

            var result = rows
                .Select(r =>
                {
                    var status = ExpiryIntake.Status(r.ExpiryDate, today, window);
                    var daysLeft = ExpiryIntake.DaysLeft(r.ExpiryDate, today);
                    return new ApiExpiringItemDto(
                        r.Id,
                        r.Code,
                        r.Name,
                        r.ProductionDate,
                        r.ExpiryDate,
                        r.ExpiryDate is null ? null : daysLeft,
                        status,
                        r.Available,
                        r.IsActive);
                })
                .Where(r => includeOk == true || r.Status != "ok")
                .ToList();

            return Results.Ok(result);
        });

        // تعديل تواريخ الصلاحية لصنف من الموبايل.
        var items = app.MapGroup("/api/items")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items));

        items.MapPost("/{id:guid}/expiry", async (
            Guid id,
            ApiItemExpiryRequest body,
            IRepository<Item> itemsRepo,
            IUnitOfWork unitOfWork,
            CancellationToken ct) =>
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var validation = ExpiryIntake.Validate(body.ProductionDate, body.ExpiryDate, today);
            if (validation is not null)
            {
                return ApiResponses.Failure(validation);
            }

            var item = await itemsRepo.Query()
                .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, ct);

            if (item is null)
            {
                return ApiResponses.NotFound("الصنف غير موجود.");
            }

            item.SetDates(body.ProductionDate, body.ExpiryDate);
            await unitOfWork.SaveChangesAsync(ct);

            return Results.Ok(new ApiExpiringItemDto(
                item.Id,
                item.Code,
                item.Name,
                item.ProductionDate,
                item.ExpiryDate,
                item.ExpiryDate is null
                    ? null
                    : ExpiryIntake.DaysLeft(item.ExpiryDate, today),
                ExpiryIntake.Status(item.ExpiryDate, today, ExpiryIntake.DefaultWindowDays),
                item.Stocks.Sum(s => s.AvailableQuantity),
                item.IsActive));
        });

        return app;
    }
}
