using CleverSys.Shared;

namespace CleverSys.Application.Abstractions;

/// <summary>ملف نسخة احتياطية موجود على القرص.</summary>
public sealed record BackupFileInfo(string FileName, string FullPath, DateTime CreatedAt, long SizeBytes);

/// <summary>
/// النسخ الاحتياطي والاسترجاع لقاعدة بيانات SQL Server.
/// الإنشاء والاسترجاع على مستوى الملف، وقاعدة الاحتفاظ (Retention) على مستوى المجلد.
/// </summary>
public interface IBackupService
{
    /// <summary>المجلد الافتراضي المقترح أول مرة: Documents\CleverSys Backup.</summary>
    string GetDefaultFolder();

    Task<Result<BackupFileInfo>> CreateBackupAsync(string folderPath, CancellationToken ct = default);

    Task<Result<IReadOnlyList<BackupFileInfo>>> ListBackupsAsync(string folderPath, CancellationToken ct = default);

    /// <summary>يمسح النسخ الزائدة عن العدد المطلوب — الأقدم أولاً، ولا يمس أحدث نسخة أبداً.</summary>
    Task<Result<IReadOnlyList<BackupFileInfo>>> ApplyRetentionAsync(string folderPath, int retentionCount, CancellationToken ct = default);

    Task<Result> RestoreBackupAsync(string fullPath, CancellationToken ct = default);

    /// <summary>
    /// يسترجع النسخة إلى قاعدة بيانات جديدة باسم مختلف (قاعدة مؤقتة للفحص/التدريب)،
    /// مع إعادة توجيه ملفات البيانات والسجل عبر MOVE. لا يمس القاعدة الحالية.
    /// </summary>
    Task<Result> RestoreBackupToNewDatabaseAsync(string fullPath, string targetDatabase, CancellationToken ct = default);
}
