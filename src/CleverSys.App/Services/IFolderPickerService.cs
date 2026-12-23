namespace CleverSys.App.Services;

/// <summary>
/// اختيار مجلد من نظام التشغيل. على ويندوز يفتح منتقي المجلدات الأصلي،
/// ولو المستخدم ألغى أو حصل خطأ يرجّع null فيفضل المسار المكتوب في الشاشة كما هو.
/// </summary>
public interface IFolderPickerService
{
    Task<string?> PickFolderAsync(string? startPath = null);
}
