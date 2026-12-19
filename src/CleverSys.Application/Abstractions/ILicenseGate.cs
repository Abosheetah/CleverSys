namespace CleverSys.Application.Abstractions;

/// <summary>
/// بوابة الترخيص/التجربة: نقطة واحدة تُسأل قبل أي أمر كتابة.
/// مبنية الآن وتُشحن غير مفعّلة، وتُفعَّل مع ميزة التجربة في المرحلة الرابعة.
/// </summary>
public interface ILicenseGate
{
    /// <summary>هل يُسمح بأمر كتابة الآن؟ عند الرفض يرجع سبب عربي واضح للعرض للمستخدم.</summary>
    bool AllowsWrite(out string? error);
}

/// <summary>
/// التنفيذ المؤقت: لا يمنع شيئاً. يُستبدل بتنفيذ يقرأ حالة الترخيص عند شحن التجربة،
/// دون أي تغيير في الأوامر أو في البوابة نفسها.
/// </summary>
public sealed class InactiveLicenseGate : ILicenseGate
{
    public bool AllowsWrite(out string? error)
    {
        error = null;
        return true;
    }
}
