using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Stocktakes;

/// <summary>
/// بند جرد زي ما بيتعرض للعامل: الكمية المعدودة بس.
/// رصيد النظام والفرق بيتعرضوا للمالك بعد التسليم — الجرد أعمى للعامل.
/// </summary>
public sealed record StocktakeLineDto(
    Guid Id,
    Guid ItemId,
    string? ItemCode,
    string? ItemName,
    decimal CountedQuantity,
    decimal? SystemQuantity,
    decimal? Variance);

public sealed record StocktakeDto(
    Guid Id,
    string Number,
    Guid WarehouseId,
    string? WarehouseName,
    StocktakeStatus Status,
    string StatusName,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    DateTime? ApprovedAt,
    string? ApprovalReason,
    bool HasVariance,
    List<StocktakeLineDto> Lines);

public static class StocktakeStatusNames
{
    public static string Name(StocktakeStatus status) => status switch
    {
        StocktakeStatus.Counting => "جاري العد",
        StocktakeStatus.PendingApproval => "مستني اعتماد المالك",
        StocktakeStatus.Approved => "معتمد",
        StocktakeStatus.Cancelled => "ملغي",
        _ => status.ToString(),
    };
}

public static class StocktakeMapper
{
    public static StocktakeDto ToDto(
        StocktakeSession session,
        Dictionary<Guid, (string? Code, string? Name)> itemLookup,
        string? warehouseName)
    {
        // الجرد أعمى: طول ما العد شغال، رصيد النظام والفرق مش بيتعرضوا.
        var showSystem = session.Status != StocktakeStatus.Counting;

        return new StocktakeDto(
            session.Id,
            session.Number,
            session.WarehouseId,
            warehouseName ?? session.Warehouse?.Name,
            session.Status,
            StocktakeStatusNames.Name(session.Status),
            session.StartedAt,
            session.SubmittedAt,
            session.ApprovedAt,
            session.ApprovalReason,
            showSystem && session.HasVariance,
            session.Lines
                .Select(l => new StocktakeLineDto(
                    l.Id,
                    l.ItemId,
                    itemLookup.TryGetValue(l.ItemId, out var info) ? info.Code : null,
                    itemLookup.TryGetValue(l.ItemId, out var info2) ? info2.Name : null,
                    l.CountedQuantity,
                    showSystem ? l.SystemQuantity : null,
                    showSystem ? l.Variance : null))
                .ToList());
    }
}
