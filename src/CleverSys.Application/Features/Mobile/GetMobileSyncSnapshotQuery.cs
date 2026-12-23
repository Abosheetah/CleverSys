using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Mobile;

public sealed record SyncItemDto(
    Guid Id,
    string Code,
    string Name,
    string UnitName,
    decimal SellingPrice,
    decimal Quantity,
    decimal DangerQuantity,
    bool IsActive,
    bool IsDeleted,
    DateTime UpdatedAt);

public sealed record SyncCustomerDto(
    Guid Id,
    string Code,
    string Name,
    string? Mobile,
    decimal CreditLimit,
    bool IsActive,
    bool IsDeleted,
    DateTime UpdatedAt);

/// <summary>
/// المزامنة للسحب بس: التطبيق بيبعت آخر وقت عنده، والسيرفر بيرجّع اللي اتغير بعده.
/// المحذوف بييجي بـ IsDeleted = true عشان التطبيق يمسحه محليًا.
/// </summary>
public sealed record MobileSyncSnapshotDto(
    DateTime ServerTimeUtc,
    DateTime SinceUtc,
    List<SyncItemDto> Items,
    List<SyncCustomerDto> Customers);

public sealed record GetMobileSyncSnapshotQuery(DateTime? SinceUtc = null, int Limit = 300)
    : IRequest<Result<MobileSyncSnapshotDto>>;

public sealed class GetMobileSyncSnapshotQueryHandler(
    IRepository<Item> items,
    IRepository<Customer> customers)
    : IRequestHandler<GetMobileSyncSnapshotQuery, Result<MobileSyncSnapshotDto>>
{
    public async Task<Result<MobileSyncSnapshotDto>> Handle(GetMobileSyncSnapshotQuery request, CancellationToken ct)
    {
        var since = request.SinceUtc ?? new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        if (since.Kind != DateTimeKind.Utc)
        {
            since = DateTime.SpecifyKind(since, DateTimeKind.Utc);
        }

        var limit = request.Limit <= 0 ? 300 : Math.Min(request.Limit, 1000);

        var itemList = await items.Query()
            .AsNoTracking()
            .Include(i => i.Stocks)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => (i.ModifiedAt ?? i.CreatedAt) > since)
            .OrderBy(i => i.ModifiedAt ?? i.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

        var customerList = await customers.Query()
            .AsNoTracking()
            .Where(c => (c.ModifiedAt ?? c.CreatedAt) > since)
            .OrderBy(c => c.ModifiedAt ?? c.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

        var dto = new MobileSyncSnapshotDto(
            DateTime.UtcNow,
            since,
            itemList.Select(i => new SyncItemDto(
                i.Id,
                i.Code,
                i.Name,
                i.Units.FirstOrDefault(u => u.ConversionFactor == 1m)?.UnitOfMeasure?.Name ?? string.Empty,
                i.FinalSellingPrice ?? i.DefaultSellingPrice,
                i.Stocks.Sum(s => s.Quantity),
                i.Stocks.Sum(s => s.DangerQuantity),
                i.IsActive,
                i.IsDeleted,
                i.ModifiedAt ?? i.CreatedAt)).ToList(),
            customerList.Select(c => new SyncCustomerDto(
                c.Id,
                c.Code,
                c.Name,
                c.Contact.Mobile,
                c.CreditLimit,
                c.IsActive,
                c.IsDeleted,
                c.ModifiedAt ?? c.CreatedAt)).ToList());

        return Result<MobileSyncSnapshotDto>.Success(dto);
    }
}
