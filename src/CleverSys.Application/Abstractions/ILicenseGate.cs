namespace CleverSys.Application.Abstractions;

/// <summary>
/// بوابة الترخيص/التجربة: نقطة واحدة تُسأل قبل أي أمر كتابة.
/// بعد انتهاء التجربة يبقى البرنامج يعمل للقراءة والطباعة فقط، فلا يُقفل البرنامج
/// ولا يمنع صاحبه من رؤية بياناته أو طباعة مستنداته.
/// </summary>
public interface ILicenseGate
{
    /// <summary>هل يُسمح بأمر كتابة الآن؟ عند الرفض يرجع سبب عربي واضح للعرض للمستخدم.</summary>
    bool AllowsWrite(out string? error);
}
