using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// مهمة طباعة — صف في قائمة انتظار الطباعة لكل مستند (فاتورة/مردود/إشعار/سند قبض).
/// يحمل لقطات القالب وملف الشركة المستخدمة وقت الطلب (TemplateVersion/ProfileLayoutVersion)
/// حتى لا تتأثر إعادة الطباعة بأي تغييرات لاحقة، وكذلك حالة آلة الحالة: مجدولة → قيد المعالجة → مطبوعة/فاشلة.
/// يدعم الآن طباعة ملصقات الباركود بالاضافة إلى إيصالات الورقية العادية.
/// </summary>
public class PrintJob : AuditableEntity
{
    public const int DocumentNumberMaxLength = 50;
    public const int PrinterNameMaxLength = 150;
    public const int LastErrorMaxLength = 500;
    public const int PreferredLotNumberMaxLength = 50;
    public const int MaxAttempts = 3;

    public ReceiptDocumentType DocumentType { get; private set; }
    public Guid DocumentId { get; private set; }
    public string DocumentNumber { get; private set; } = string.Empty;

    public Guid TemplateId { get; private set; }
    public int TemplateVersion { get; private set; }

    public Guid? ProfileId { get; private set; }
    public int ProfileLayoutVersion { get; private set; }

    /// <summary>فرع المستند وقت الإصدار — يُستعان به في إعادة الطباعة لتطبيق ترويسة الفرع الأصلي.</summary>
    public Guid? BranchId { get; private set; }
    public int BranchLayoutVersion { get; private set; }

    public int Copies { get; private set; }
    public string? PrinterName { get; private set; }

    /// <summary>إعادة طباعة وليست الطباعة الأولى للمستند.</summary>
    public bool IsReprint { get; private set; }

    public Guid? ReprintOfJobId { get; private set; }

    /// <summary>نوع مهمة الطباعة: إيصال أو ملصق باركود.</summary>
    public PrintJobType PrintJobType { get; private set; } = PrintJobType.Receipt;

    public PrintJobStatus Status { get; private set; } = PrintJobStatus.Queued;

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public DateTime? PrintedAt { get; private set; }

    /// <summary>
    /// قيمة الباركود للطباعة (عند PrintJobType == BarcodeLabel).
    /// </summary>
    public string? BarcodeValue { get; private set; }

    /// <summary>
    /// المعرف المئوي لقالب الملصق (عند PrintJobType == BarcodeLabel).
    /// </summary>
    public Guid? LabelTemplateId { get; private set; }

    /// <summary>
    /// المعرف المئوي لإعدادات الطابعة (عند PrintJobType == BarcodeLabel).
    /// </summary>
    public Guid? PrinterConfigurationId { get; private set; }

    /// <summary>
    /// الدفعة التي اختارها المستخدم للملصق (اختياري). لو فاضية، الملصق يطبع صلاحية
    /// أقرب دفعة (FEFO) وقت الطباعة.
    /// </summary>
    public string? PreferredLotNumber { get; private set; }

    protected PrintJob()
    {
    }

    private PrintJob(
        ReceiptDocumentType documentType,
        Guid documentId,
        string documentNumber,
        Guid templateId,
        int templateVersion,
        Guid? profileId,
        int profileLayoutVersion,
        Guid? branchId,
        int branchLayoutVersion,
        int copies,
        string? printerName,
        bool isReprint,
        Guid? reprintOfJobId,
        PrintJobType printJobType,
        string? barcodeValue = null,
        Guid? labelTemplateId = null,
        Guid? printerConfigurationId = null,
        string? preferredLotNumber = null)
    {
        DocumentType = documentType;
        DocumentId = documentId;
        DocumentNumber = documentNumber;
        TemplateId = templateId;
        TemplateVersion = templateVersion;
        ProfileId = profileId;
        ProfileLayoutVersion = profileLayoutVersion;
        BranchId = branchId;
        BranchLayoutVersion = branchLayoutVersion;
        Copies = copies;
        PrinterName = printerName;
        IsReprint = isReprint;
        ReprintOfJobId = reprintOfJobId;
        PrintJobType = printJobType;
        BarcodeValue = barcodeValue;
        LabelTemplateId = labelTemplateId;
        PrinterConfigurationId = printerConfigurationId;
        PreferredLotNumber = preferredLotNumber;
    }

    public static PrintJob Create(
        ReceiptDocumentType documentType,
        Guid documentId,
        string documentNumber,
        Guid templateId,
        int templateVersion,
        Guid? profileId,
        int profileLayoutVersion,
        Guid? branchId = null,
        int branchLayoutVersion = 1,
        int copies = PrintConfiguration.DefaultCopiesValue,
        string? printerName = null,
        bool isReprint = false,
        Guid? reprintOfJobId = null,
        PrintJobType printJobType = PrintJobType.Receipt,
        string? barcodeValue = null,
        Guid? labelTemplateId = null,
        Guid? printerConfigurationId = null,
        string? preferredLotNumber = null)
    {
        if (documentType is ReceiptDocumentType.None && printJobType == PrintJobType.Receipt)
        {
            throw new ArgumentException("نوع المستند غير معروف.", nameof(documentType));
        }

        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("مرجع المستند مطلوب.", nameof(documentId));
        }

        if (templateId == Guid.Empty)
        {
            throw new ArgumentException("قالب الطباعة مطلوب.", nameof(templateId));
        }

        if (copies is < 1 or > ReceiptTemplate.MaxCopies)
        {
            throw new ArgumentException($"عدد النسخ يجب أن يكون بين 1 و {ReceiptTemplate.MaxCopies}.", nameof(copies));
        }

        return new PrintJob(
            documentType,
            documentId,
            documentNumber.Trim(),
            templateId,
            templateVersion,
            profileId,
            profileLayoutVersion,
            branchId,
            branchLayoutVersion,
            copies,
            NormalizePrinter(printerName),
            isReprint,
            reprintOfJobId,
            printJobType,
            barcodeValue,
            labelTemplateId,
            printerConfigurationId,
            NormalizeLot(preferredLotNumber));
    }

    public void MarkProcessing()
    {
        if (Status == PrintJobStatus.Printed)
        {
            throw new InvalidOperationException("لا يمكن إعادة معالجة مهمة طُبعت بالفعل.");
        }

        Status = PrintJobStatus.Processing;
        Touch();
    }

    public void MarkPrinted()
    {
        if (Status != PrintJobStatus.Processing)
        {
            throw new InvalidOperationException("لا يمكن وضع مهمة كمطبوعة إلا أثناء المعالجة.");
        }

        Status = PrintJobStatus.Printed;
        PrintedAt = DateTime.UtcNow;
        Touch();
    }

    public void MarkFailed(string error)
    {
        if (Status == PrintJobStatus.Printed)
        {
            throw new InvalidOperationException("لا يمكن إفشال مهمة طُبعت بالفعل.");
        }

        Status = PrintJobStatus.Failed;
        Attempts++;
        LastError = NormalizeError(error);
        Touch();
    }

    /// <summary>إعادة محاولة مهمة فاشلة — تعود للمجدولة دون تصفير عدد المحاولات.</summary>
    public void Retry()
    {
        if (Status != PrintJobStatus.Failed)
        {
            throw new InvalidOperationException("يمكن إعادة المحاولة للمهام الفاشلة فقط.");
        }

        if (Attempts >= MaxAttempts)
        {
            throw new InvalidOperationException($"المهمة استنفدت محاولاتها ({MaxAttempts}).");
        }

        Status = PrintJobStatus.Queued;
        Touch();
    }

    /// <summary>رقم الدفعة يتخزن من غير مسافات زايدة، والفاضي يبقى null.</summary>
    private static string? NormalizeLot(string? lotNumber) =>
        string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim();

    private static string? NormalizePrinter(string? printerName) =>
        string.IsNullOrWhiteSpace(printerName) ? null : printerName.Trim();

    private static string NormalizeError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            throw new ArgumentException("وصف الخطأ مطلوب.", nameof(error));
        }

        return error.Trim().Length > LastErrorMaxLength
            ? error.Trim()[..LastErrorMaxLength]
            : error.Trim();
    }
}
