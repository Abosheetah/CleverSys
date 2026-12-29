namespace CleverSys.Application.Abstractions;

/// <summary>
/// يعيد تقييم حالة الترخيص من قاعدة البيانات ويعيد ضبط بوابات الكتابة.
/// يُنادى بعد إقلاع البرنامج وبعد التفعيل، ودورياً لتسجيل آخر وقت شوهد فيه البرنامج.
/// </summary>
public interface ILicenseStateRefresher
{
    Task RefreshAsync(CancellationToken ct = default);
}
