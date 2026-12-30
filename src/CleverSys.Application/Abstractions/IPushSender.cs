namespace CleverSys.Application.Abstractions;

/// <summary>
/// إرسال إشعار Push لجهاز مستخدم. التنفيذ الفعلي بيحتاج مفاتيح Firebase،
/// ولو المفاتيح مش متظبطة الإرسال بيتخطى بهدوء مع تسجيل في اللوج.
/// </summary>
public interface IPushSender
{
    /// <summary>هل الإرسال متاح فعلاً (مفاتيح Firebase موجودة)؟</summary>
    bool IsConfigured { get; }

    Task SendAsync(IReadOnlyCollection<string> tokens, string title, string body, CancellationToken ct = default);
}
