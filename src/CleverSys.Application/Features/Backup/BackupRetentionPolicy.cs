namespace CleverSys.Application.Features.Backup;

/// <summary>
/// سياسة الاحتفاظ بالنسخ الاحتياطية — منطق خالص بلا ملفات ولا قاعدة بيانات، عشان يُختبر مباشرة.
/// القاعدة: نحتفظ بالأحدث أولاً، وأحدث نسخة سليمة لا تُمس أبداً حتى لو المستخدم قلّل العدد لـ ١.
/// </summary>
public static class BackupRetentionPolicy
{
    /// <summary>يرجّع الملفات اللي لازم تتمسح (الأقدم)، وقائمة فاضية لو مفيش زيادة.</summary>
    public static IReadOnlyList<T> SelectForDeletion<T>(IReadOnlyList<T> backups, int retentionCount, Func<T, DateTime> createdAt)
    {
        if (backups is null || backups.Count == 0)
        {
            return [];
        }

        var keep = retentionCount < 1 ? 1 : retentionCount;

        var ordered = backups
            .OrderByDescending(createdAt)
            .ToList();

        if (ordered.Count <= keep)
        {
            return [];
        }

        return ordered.Skip(keep).ToList();
    }
}
