namespace CleverSys.Application.Abstractions;

/// <summary>
/// أمر كتابة يُسمح به حتى لو كانت النسخة غير مفعّلة أو انتهت تجربتها.
/// للطباعة فقط (العميل يقدر يقرأ ويطبع) ولتفعيل الترخيص نفسه،
/// وإلا ما كان للعميل سبيل لتفعيل النسخة بعد انتهاء التجربة.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class LicenseExemptAttribute : Attribute
{
}
