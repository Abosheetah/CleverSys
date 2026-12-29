namespace CleverSys.Domain.Enums;

/// <summary>
/// نوع الإشعار الداخلي — حاليًا يرتبط بأقساط التقسيط المستحقة.
/// </summary>
public enum NotificationKind
{
    InstallmentDue = 1,

    /// <summary>سند تعدّى الحد المرجعي — تنبيه للمالك والمدير، مش منع للسند.</summary>
    VoucherOverReference = 2,
}

/// <summary>
/// مزوّد إرسال رسائل واتساب المباشر (بدون فتح التطبيق).
/// </summary>
public enum WhatsAppProvider
{
    UltraMsg = 1,
    GreenApi = 2,
}