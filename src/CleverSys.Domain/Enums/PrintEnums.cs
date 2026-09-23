namespace CleverSys.Domain.Enums;

/// <summary>
/// نظام توليد مخرجات الطباعة للقالب — أمر حرارية ESC/POS أو مستند A4 (PDF/HTML).
/// </summary>
public enum ReceiptEncoding
{
    EscPos = 1,
    Pdf = 2,
}

/// <summary>
/// أنواع قوالب إيصالات الطباعة — حراري ضيق/عريض، أو فاتورة ضريبية A4 / مبسطة A4.
/// يحدد النوع عرض الورق ونظام الطابعة (ESC/POS أو PDF).
/// </summary>
public enum ReceiptTemplateType
{
    Thermal58 = 1,
    Thermal80 = 2,
    A4TaxInvoice = 3,
    A4Simplified = 4,
}

/// <summary>
/// أنواع المستندات القابلة للطباعة — تُخزَّن كـ Flags على القالب لتحديد المستندات التي يغطيها.
/// </summary>
[Flags]
public enum ReceiptDocumentType : long
{
    None = 0,
    SaleReceipt = 1 << 0,
    SalesReturn = 1 << 1,
    CreditNote = 1 << 2,
    DebitNote = 1 << 3,
    CustomerPayment = 1 << 4,
    AdvanceReceipt = 1 << 5,

    All = SaleReceipt | SalesReturn | CreditNote | DebitNote | CustomerPayment | AdvanceReceipt,
}

/// <summary>
/// سلوك الطباعة الفوري عند إتمام البيع حسب تفضيل المستخدم.
/// </summary>
public enum PrintTrigger
{
    PromptBeforePrint = 0,
    AutoPrint = 1,
    ManualOnly = 2,
}

/// <summary>
/// حالة مهمة الطباعة في قائمة الانتظار.
/// </summary>
public enum PrintJobStatus
{
    Queued = 0,
    Processing = 1,
    Printed = 2,
    Failed = 3,
}

/// <summary>
/// نوع مهمة الطباعة: إيصال أو ملصق باركود.
/// </summary>
public enum PrintJobType
{
    Receipt = 1,
    BarcodeLabel = 2,
}