using CleverSys.Shared;

namespace CleverSys.Application.Abstractions;

/// <summary>
/// تكلفة الوارد أولاً صادر أولاً (FIFO): كل كمية داخلة بتفتح طبقة بسعرها،
/// وأي كمية خارجة بتتخصم من أقدم طبقة ليها رصيد.
/// </summary>
public interface IFifoCostService
{
    /// <summary>يفتح طبقة تكلفة جديدة للكمية الداخلة (شراء، رصيد افتتاحي، زيادة جرد، تحويل داخل).</summary>
    void AddLayer(
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        DateTime receivedAt,
        string sourceType,
        Guid? sourceId = null,
        string? reference = null,
        string? lotNumber = null,
        DateOnly? productionDate = null,
        DateOnly? expiryDate = null);

    /// <summary>
    /// يستهلك كمية من أقدم الطبقات ويرجّع إجمالي تكلفتها.
    /// لو الطبقات مش كافية (مخزون قديم قبل الميزة) بيكمّل بـ fallbackUnitCost.
    /// </summary>
    Task<Result<decimal>> ConsumeAsync(
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal fallbackUnitCost,
        string sourceType,
        DateTime occurredAt,
        Guid? sourceId = null,
        Guid? sourceLineId = null,
        CancellationToken ct = default);

    /// <summary>
    /// يرجّع كمية للطبقات اللي خرجت منها أصلاً (مرتجع بيع) ويرجّع تكلفتها.
    /// </summary>
    Task<Result<decimal>> RestoreAsync(
        Guid itemId,
        Guid warehouseId,
        Guid sourceLineId,
        decimal quantity,
        decimal fallbackUnitCost,
        CancellationToken ct = default);
}
