namespace CleverSys.Api.Contracts;

// ── شاشة البيع من الموبايل ────────────────────────────────────────────────
// كل الأنواع هنا للقراءة والعرض بس. أي كتابة بتم عن طريق أوامر البرنامج
// الموجودة (CreateSalesInvoiceCommand / EnqueuePrintJobCommand) — مفيش منطق بيع جديد.

/// <summary>مخزن يظهر للكاشير في شاشة البيع.</summary>
public sealed record ApiSaleWarehouseDto(Guid Id, string Name);

/// <summary>
/// سياق شاشة البيع: المخازن المتاحة، نسبة الخصم المسموحة للكاشير،
/// وهل اللي داخل يقدر يوافق على خصم أعلى من النسبة (مدير/صاحب محل).
/// </summary>
public sealed record ApiSaleContextDto(
    IReadOnlyList<ApiSaleWarehouseDto> Warehouses,
    Guid? DefaultWarehouseId,
    decimal CashierDiscountPercent,
    bool CanApproveDiscount,
    string CashierName,
    string Role);

/// <summary>نتيجة بحث في أصناف البيع — بدون أي تكلفة أو هامش (زي شاشة البرنامج).</summary>
public sealed record ApiSaleItemHitDto(
    Guid Id,
    string Code,
    string Name,
    decimal SellingPrice,
    decimal AvailableQuantity,
    bool IsWeighed);

public sealed record ApiSaleUnitDto(
    Guid Id,
    string Name,
    decimal ConversionFactor,
    decimal SellingPrice,
    decimal? WholesalePrice = null,
    string MeasurementKind = "count");

/// <summary>صنف جاهز للسلة: الوحدة الأساسية وسعرها والمتاح في المخزن.</summary>
public sealed record ApiSaleItemDetailsDto(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    string UnitName,
    decimal SellingPrice,
    decimal AvailableQuantity,
    IReadOnlyList<ApiSaleUnitDto> Units,
    DateOnly? ExpiryDate,
    bool IsWeighed = false,
    string MeasurementKind = "count");

/// <summary>
/// رد الباركود: الصنف + الوحدة اللي الباركود بيخصها (ممكن تكون عبوة مش الوحدة الأساسية)
/// + وصف النوع لو الباركود مربوط بنوع معين.
/// </summary>
public sealed record ApiSaleBarcodeDto(
    ApiSaleItemDetailsDto Item,
    Guid? ItemUnitId,
    string? VariantDescription,
    decimal? UnitPriceOverride,
    decimal? QuantityOverride);

/// <summary>عميل البيع الآجل: الرصيد وحد الائتمان عشان التطبيق ينبّه قبل الحفظ.</summary>
public sealed record ApiSaleCustomerDto(
    Guid Id,
    string Code,
    string Name,
    string CompanyName,
    string? Mobile,
    decimal Balance,
    decimal CreditLimit,
    bool IsActive,
    string CustomerType = "Retail");

/// <summary>
/// طلب فتح ملف عميل آجل من الموبايل: الاسم إلزامي، والموبايل اختياري
/// (لو موجود ومتسجل قبل كده السيرفر بيرجّع الملف الموجود بدل ما يفتح ملف مكرر).
/// </summary>
public sealed record ApiSaleCustomerCreateRequest(
    string Name,
    string? CompanyName = null,
    string? Mobile = null,
    string? Phone = null,
    string? Address = null,
    string? City = null,
    decimal CreditLimit = 0,
    string? CustomerType = null);

/// <summary>نتيجة فتح الملف: العميل، وهل كان موجود قبل كده بنفس الموبايل.</summary>
public sealed record ApiSaleCustomerCreatedDto(ApiSaleCustomerDto Customer, bool Existing);

/// <summary>بند في تذكرة البيع الجاية من الموبايل.</summary>
public sealed record ApiSaleLineRequest(
    Guid ItemId,
    Guid ItemUnitId,
    decimal Quantity,
    decimal UnitPrice,
    string? ScannedBarcode = null,
    string? VariantDescription = null);

/// <summary>
/// طلب إصدار فاتورة بيع من الموبايل.
/// ClientRequestId: معرّف التذكرة على الموبايل — نفس المعرّف لو اتبعت تاني بيرجّع نفس الفاتورة
/// ومش بيعمل فاتورة مكررة (شبكة قطعت وسط الحفظ مثلاً).
/// ManagerUsername/ManagerPassword: بتبعت بس لو الخصم أكبر من المسموح للكاشير.
/// ShiftId: بتيجي من صاحب المحل/المدير بس — يختار يبيع على أنهي وردية مفتوحة.
/// أي حد تاني لو بعتها بتتجاهل، والوردية بتتحدد من جلسته هو.
/// </summary>
public sealed record ApiSaleInvoiceRequest(
    Guid WarehouseId,
    string PaymentType,
    Guid? CustomerId,
    decimal PaidAmount,
    string? Notes,
    string? ClientRequestId,
    string? ManagerUsername,
    string? ManagerPassword,
    bool AllowExpiredLots,
    IReadOnlyList<ApiSaleLineRequest> Lines,
    decimal InvoiceDiscount = 0,
    Guid? ShiftId = null);

public sealed record ApiSaleReceiptLineDto(
    Guid ItemId,
    string ItemName,
    string UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

/// <summary>
/// إيصال البيع اللي بيرجع للموبايل: الأرقام اللي على الفاتورة نفسها،
/// مع الخصم الفعلي وسقفه عشان الكاشير يشوف اللي حصل بالظبط.
/// </summary>
public sealed record ApiSaleReceiptDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    string PaymentType,
    Guid? CustomerId,
    string? CustomerName,
    string WarehouseName,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal InvoiceDiscount,
    decimal Total,
    decimal PaidAmount,
    decimal RemainingAmount,
    decimal DiscountGiven,
    decimal DiscountCeiling,
    string? DiscountApprovedBy,
    bool AlreadyProcessed,
    IReadOnlyList<ApiSaleReceiptLineDto> Lines);

/// <summary>رد طباعة الإيصال: اتضافت مهمة طباعة على جهاز المحل.</summary>
public sealed record ApiSalePrintDto(Guid JobId, string DocumentNumber);

/// <summary>بند في طلب المرتجع الجاي من الموبايل.</summary>
public sealed record ApiSalesReturnLineRequest(Guid SalesInvoiceItemId, decimal Quantity);

/// <summary>
/// طلب مرتجع من الموبايل: السبب إلزامي، وطريقة الرد (كاش/رصيد) اختيارية،
/// والمرتجع القديم بيرفضه السيرفر إلا لو اللي بيعمل المرتجع صاحب المحل.
/// </summary>
public sealed record ApiSalesReturnRequest(
    Guid SalesInvoiceId,
    Guid? WarehouseId,
    string? Reason,
    List<ApiSalesReturnLineRequest>? Items,
    string? RefundMode = null,
    string? Notes = null);
