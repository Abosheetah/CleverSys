using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Backup;

/// <summary>
/// المسار الواحد لأي نسخة احتياطية — يدوية من الزر أو يومية من المجدول.
/// بياخد المجلد والعدد من الإعدادات، يعمل النسخة، يطبّق سياسة الاحتفاظ، ويسجّل الوقت.
/// </summary>
public sealed class BackupRunner(
    IRepository<BackupSetting> settings,
    IBackupService backupService,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<BackupFileDto>> RunAsync(CancellationToken ct = default)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);

        var folder = string.IsNullOrWhiteSpace(setting?.FolderPath)
            ? backupService.GetDefaultFolder()
            : setting!.FolderPath!;

        var created = await backupService.CreateBackupAsync(folder, ct);
        if (!created.IsSuccess)
        {
            return Result<BackupFileDto>.Failure(created.Error!);
        }

        var retention = setting?.RetentionCount ?? BackupSetting.DefaultRetentionCount;
        var trimmed = await backupService.ApplyRetentionAsync(folder, retention, ct);
        if (!trimmed.IsSuccess)
        {
            return Result<BackupFileDto>.Failure(trimmed.Error!);
        }

        if (setting is null)
        {
            setting = BackupSetting.Create(folder);
            settings.Add(setting);
        }

        setting.MarkBackupDone(DateTime.Now);
        await unitOfWork.SaveChangesAsync(ct);

        var file = created.Value!;
        return Result<BackupFileDto>.Success(new BackupFileDto(file.FileName, file.FullPath, file.CreatedAt, file.SizeBytes));
    }
}
