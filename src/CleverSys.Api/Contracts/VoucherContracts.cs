namespace CleverSys.Api.Contracts;

/// <summary>طلب سند قبض من الموبايل — تحصيل من عميل.</summary>
public sealed record ReceiptVoucherRequest(
    string? ClientRequestId,
    Guid CustomerId,
    decimal Amount,
    string? PaymentMethod,
    DateTime? PaymentDate,
    string? Notes,
    string? DeviceModel = null,
    string? OsVersion = null);

/// <summary>طلب سند صرف من الموبايل — دفع لمورد.</summary>
public sealed record PaymentVoucherRequest(
    string? ClientRequestId,
    Guid SupplierId,
    decimal Amount,
    string? PaymentMethod,
    DateTime? PaymentDate,
    string? Notes,
    string? DeviceModel = null,
    string? OsVersion = null);

/// <summary>
/// رد السند. alreadyProcessed=true معناها إن العملية دي كانت اترحّلت قبل كده بنفس المفتاح.
/// PostedAtUtc هو وقت الترحيل على جهاز المحل، وCreatedBy هو المستخدم صاحب التوكن.
/// </summary>
public sealed record VoucherResponse(
    Guid Id,
    string Number,
    decimal Amount,
    string Kind,
    bool AlreadyProcessed,
    DateTime PostedAtUtc)
{
    public string? CreatedBy { get; init; }

    public string? Device { get; init; }
}

/// <summary>عنصر قائمة اختيار (عميل أو مورد) في شاشات السندات.</summary>
public sealed record PartyPickerItem(
    Guid Id,
    string Code,
    string Name,
    string CompanyName,
    string? Mobile,
    decimal Balance);

/// <summary>
/// تعديل الحدود المرجعية للسندات. مفيش حدود منع: السند بيتسجّل عادي،
/// وتعدّي أي حد مرجعي بيبعت إشعار للمالك والمدير.
/// </summary>
public sealed record VoucherReferenceLimitsRequest(
    bool AlertEnabled,
    decimal PerVoucher,
    decimal PerEmployeeDaily,
    decimal PerBranchDaily);
