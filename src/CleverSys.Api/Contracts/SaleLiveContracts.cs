namespace CleverSys.Api.Contracts;

// ── شاشة المبيعات المباشرة (صاحب المحل) ───────────────────────────────────
// قراءة بس: أرقام النهاردة وآخر الفواتير اللي بتتسجل على الكاشير لحظة بلحظة.

/// <summary>فاتورة في قايمة المبيعات المباشرة — بدون تكلفة أو هامش.</summary>
public sealed record ApiSaleLiveInvoiceDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    string? CustomerName,
    string CashierName,
    string WarehouseName,
    string PaymentType,
    decimal Total,
    decimal ReturnedAmount);

/// <summary>
/// ملخص المبيعات المباشرة: إجمالي النهاردة (كاش/آجل)، عدد الفواتير،
/// والمرتجعات، وآخر الفواتير اللي اتسجلت.
/// </summary>
public sealed record ApiSaleLiveDto(
    DateTime GeneratedAt,
    DateTime DayStart,
    int InvoiceCount,
    decimal TotalSales,
    decimal CashSales,
    decimal CreditSales,
    decimal ReturnedAmount,
    decimal AverageInvoice,
    IReadOnlyList<ApiSaleLiveInvoiceDto> Recent);
