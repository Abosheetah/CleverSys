using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Printing;

/// <summary>دفعة متاحة للصنف: رقمها وصلاحيتها والمتبقي منها في المخزن.</summary>
public sealed record LabelLotDto(string LotNumber, DateOnly? ExpiryDate, decimal RemainingQuantity);

/// <summary>الدفعات المتاحة لصنف، والدفعة اللي الملصق هيتطبع عليها.</summary>
public sealed record LabelLotsDto(string? LotNumber, DateOnly? ExpiryDate, IReadOnlyList<LabelLotDto> AvailableLots);

/// <summary>
/// الدفعات المتاحة لصنف في الملصق: اللي المستخدم اختارها لو لسه ليها رصيد،
/// وإلا أقرب صلاحية (FEFO) — نفس ترتيب صرف المخزون.
/// </summary>
public sealed record GetLabelLotsQuery(Guid ItemId, string? PreferredLotNumber = null)
    : IRequest<Result<LabelLotsDto>>;

public sealed class GetLabelLotsQueryHandler(IRepository<InventoryCostLayer> layers)
    : IRequestHandler<GetLabelLotsQuery, Result<LabelLotsDto>>
{
    public async Task<Result<LabelLotsDto>> Handle(GetLabelLotsQuery request, CancellationToken ct)
    {
        var empty = new LabelLotsDto(null, null, Array.Empty<LabelLotDto>());

        if (request.ItemId == Guid.Empty)
        {
            return Result<LabelLotsDto>.Success(empty);
        }

        // نفس الدفعة ممكن تكون موزّعة على أكتر من طبقة (شحنة مقسومة أو استلام على مرتين)،
        // فبنجمّعها على رقم الدفعة في الذاكرة.
        var rows = await layers.Query()
            .AsNoTracking()
            .Where(l => l.ItemId == request.ItemId
                        && l.RemainingQuantity > 0m
                        && l.LotNumber != null
                        && l.LotNumber != "")
            .Select(l => new { l.LotNumber, l.ExpiryDate, l.RemainingQuantity })
            .ToListAsync(ct);

        var available = LabelLotSelection.Aggregate(
            rows.Select(r => (r.LotNumber, r.ExpiryDate, r.RemainingQuantity)));

        var chosen = LabelLotSelection.Choose(available, request.PreferredLotNumber);

        return Result<LabelLotsDto>.Success(new LabelLotsDto(chosen?.LotNumber, chosen?.ExpiryDate, available));
    }
}

/// <summary>
/// قواعد اختيار الدفعة للملصق — دالة نقية عشان تتختبر من غير قاعدة بيانات.
/// </summary>
public static class LabelLotSelection
{
    /// <summary>
    /// تجميع طبقات التكلفة في دفعات: المتبقي مجموع، والصلاحية أقرب صلاحية بين طبقات الدفعة،
    /// والترتيب زي صرف المخزون: اللي مالوش صلاحية في الآخر، وبعدين الأقرب انتهاءً.
    /// </summary>
    public static IReadOnlyList<LabelLotDto> Aggregate(
        IEnumerable<(string? LotNumber, DateOnly? ExpiryDate, decimal RemainingQuantity)> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);

        return layers
            .Where(layer => !string.IsNullOrWhiteSpace(layer.LotNumber))
            .GroupBy(layer => layer.LotNumber!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => new LabelLotDto(
                group.Key,
                EarliestExpiry(group.Select(layer => layer.ExpiryDate)),
                group.Sum(layer => layer.RemainingQuantity)))
            .OrderBy(lot => lot.ExpiryDate is null)
            .ThenBy(lot => lot.ExpiryDate)
            .ThenBy(lot => lot.LotNumber, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// الدفعة المختارة: اللي المستخدم اختارها لو لسه موجودة، وإلا أول دفعة في الترتيب (FEFO).
    /// </summary>
    public static LabelLotDto? Choose(IReadOnlyList<LabelLotDto> available, string? preferredLotNumber)
    {
        ArgumentNullException.ThrowIfNull(available);

        if (available.Count == 0)
        {
            return null;
        }

        var preferred = preferredLotNumber?.Trim();
        if (!string.IsNullOrEmpty(preferred))
        {
            var match = available.FirstOrDefault(
                lot => string.Equals(lot.LotNumber, preferred, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return available[0];
    }

    /// <summary>أقرب صلاحية في مجموعة تواريخ (فاضي لو كلها من غير صلاحية).</summary>
    private static DateOnly? EarliestExpiry(IEnumerable<DateOnly?> values)
    {
        DateOnly? earliest = null;
        foreach (var value in values)
        {
            if (value is null)
            {
                continue;
            }

            if (earliest is null || value < earliest)
            {
                earliest = value;
            }
        }

        return earliest;
    }
}
