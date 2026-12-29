using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إعدادات النسخ الاحتياطي — صف واحد يحمل مجلد الحفظ، عدد النسخ المحفوظة،
/// وهل النسخة اليومية التلقائية مفعّلة، وآخر مرة اتعملت فيها نسخة.
/// </summary>
public class BackupSetting : AuditableEntity
{
    /// <summary>العدد الافتراضي للنسخ المحفوظة — قابل للتغيير من الشاشة.</summary>
    public const int DefaultRetentionCount = 30;

    /// <summary>مجلد الحفظ اللي اختاره المستخدم. لو فاضي نستخدم المجلد الافتراضي.</summary>
    public string? FolderPath { get; private set; }

    public int RetentionCount { get; private set; } = DefaultRetentionCount;

    public bool DailyEnabled { get; private set; } = true;

    public DateTime? LastBackupAt { get; private set; }

    protected BackupSetting() { }

    private BackupSetting(string? folderPath)
    {
        FolderPath = folderPath;
        RetentionCount = DefaultRetentionCount;
        DailyEnabled = true;
    }

    public static BackupSetting Create(string? folderPath = null) => new(folderPath);

    public void Update(string? folderPath, int retentionCount, bool dailyEnabled)
    {
        if (retentionCount < 1)
        {
            throw new InvalidOperationException("عدد النسخ المحفوظة لازم يكون ١ على الأقل.");
        }

        FolderPath = string.IsNullOrWhiteSpace(folderPath) ? null : folderPath.Trim();
        RetentionCount = retentionCount;
        DailyEnabled = dailyEnabled;
        Touch();
    }

    public void MarkBackupDone(DateTime at)
    {
        LastBackupAt = at;
        Touch();
    }
}
