namespace CleverSys.Application.Abstractions;

/// <summary>كلمة مرور التنفيذ (PIN) الثابتة المطلوبة قبل أي مسح كامل.</summary>
public sealed record PurgeReport(
    long DeletedRows,
    IReadOnlyDictionary<string, long> DeletedPerTable,
    IReadOnlyDictionary<string, long> PreservedCounts);

/// <summary>نتيجة فحص ما بعد المسح — يكشف ما إذا كانت بيانات المؤسسة قد أُفرغت
/// مع بقاء بنية النظام والمستخدمين والإعدادات سليمة.</summary>
public sealed record PurgeVerification(
    bool IsClean,
    int OrgTablesEmptied,
    int PreservedTablesIntact,
    IReadOnlyDictionary<string, long> PreservedCounts,
    IReadOnlyList<string> NotEmptyOrgTables);

/// <summary>
/// خدمة المسح الكامل (Clean-Slate Purge) للبيانات التنظيمية والماجستير دي ايه
/// (عملاء/موردون/أصناف/مخازن/تصنيفات/شجرة حسابات) مع كل المعاملات التابعة،
/// مع الإبقاء على بنية النظام (المستخدمون/الأدوار/العملات/الإعدادات) فقط.
/// تنفيذها في طبقة البنية التحتية لأنها تعمل SQL خام داخل معاملة صريحة.
/// </summary>
public interface IPurgeDataService
{
    /// <summary>
    /// اسم متغير البيئة الذي يقرأ منه البرنامج رمز المسح على جهاز المشغّل.
    /// لا يوجد أي رمز ثابت داخل الشيفرة: إن لم يكن المتغير مضبوطاً يُرفض المسح.
    /// </summary>
    const string PurgePinEnvironmentVariable = "CLEVER_PURGE_PIN";

    /// <summary>
    /// يمسح كامل بيانات المؤسسة في معاملة صريحة واحدة:
    /// تعطيل القيود → حذف مجمّع حسب الترتيب الطوبولوجي → إعادة التعيين → إعادة
    /// تفعيل القيود مع التحقق (WITH CHECK). يُرفض الطلب إذا كان PIN غير صحيح.
    /// </summary>
    Task<PurgeReport> PurgeOrganizationDataAsync(string pin, CancellationToken ct = default);

    /// <summary>فحص سلامة بعد المسح: جداول المؤسسة فارغة بينما النظام سليم.</summary>
    Task<PurgeVerification> VerifyCleanSlateAsync(CancellationToken ct = default);
}