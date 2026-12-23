using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Backup;

public sealed record BackupSettingsDto(
    string FolderPath,
    bool UsesDefaultFolder,
    int RetentionCount,
    bool DailyEnabled,
    DateTime? LastBackupAt);

public sealed record BackupFileDto(string FileName, string FullPath, DateTime CreatedAt, long SizeBytes);

public sealed record GetBackupSettingsQuery() : IRequest<Result<BackupSettingsDto>>;

public sealed class GetBackupSettingsQueryHandler(
    IRepository<BackupSetting> settings,
    IBackupService backupService)
    : IRequestHandler<GetBackupSettingsQuery, Result<BackupSettingsDto>>
{
    public async Task<Result<BackupSettingsDto>> Handle(GetBackupSettingsQuery request, CancellationToken ct)
    {
        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        var folder = string.IsNullOrWhiteSpace(setting?.FolderPath)
            ? backupService.GetDefaultFolder()
            : setting!.FolderPath!;

        return Result<BackupSettingsDto>.Success(new BackupSettingsDto(
            folder,
            string.IsNullOrWhiteSpace(setting?.FolderPath),
            setting?.RetentionCount ?? BackupSetting.DefaultRetentionCount,
            setting?.DailyEnabled ?? true,
            setting?.LastBackupAt));
    }
}

public sealed record UpdateBackupSettingsCommand(string? FolderPath, int RetentionCount, bool DailyEnabled)
    : IRequest<Result<BackupSettingsDto>>;

public sealed class UpdateBackupSettingsCommandHandler(
    IRepository<BackupSetting> settings,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IBackupService backupService)
    : IRequestHandler<UpdateBackupSettingsCommand, Result<BackupSettingsDto>>
{
    public async Task<Result<BackupSettingsDto>> Handle(UpdateBackupSettingsCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<BackupSettingsDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = BackupSetting.Create();
            settings.Add(setting);
        }

        try
        {
            setting.Update(request.FolderPath, request.RetentionCount, request.DailyEnabled);
        }
        catch (InvalidOperationException ex)
        {
            return Result<BackupSettingsDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        var folder = string.IsNullOrWhiteSpace(setting.FolderPath)
            ? backupService.GetDefaultFolder()
            : setting.FolderPath!;

        return Result<BackupSettingsDto>.Success(new BackupSettingsDto(
            folder,
            string.IsNullOrWhiteSpace(setting.FolderPath),
            setting.RetentionCount,
            setting.DailyEnabled,
            setting.LastBackupAt));
    }
}

public sealed record CreateBackupNowCommand() : IRequest<Result<BackupFileDto>>;

public sealed class CreateBackupNowCommandHandler(BackupRunner runner, ICurrentUser currentUser)
    : IRequestHandler<CreateBackupNowCommand, Result<BackupFileDto>>
{
    public Task<Result<BackupFileDto>> Handle(CreateBackupNowCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Task.FromResult(Result<BackupFileDto>.Failure("يجب تسجيل الدخول أولاً."));
        }

        return runner.RunAsync(ct);
    }
}

public sealed record GetBackupFilesQuery() : IRequest<Result<IReadOnlyList<BackupFileDto>>>;

public sealed class GetBackupFilesQueryHandler(
    IRepository<BackupSetting> settings,
    IBackupService backupService)
    : IRequestHandler<GetBackupFilesQuery, Result<IReadOnlyList<BackupFileDto>>>
{
    public async Task<Result<IReadOnlyList<BackupFileDto>>> Handle(GetBackupFilesQuery request, CancellationToken ct)
    {
        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        var folder = string.IsNullOrWhiteSpace(setting?.FolderPath)
            ? backupService.GetDefaultFolder()
            : setting!.FolderPath!;

        var files = await backupService.ListBackupsAsync(folder, ct);
        if (!files.IsSuccess)
        {
            return Result<IReadOnlyList<BackupFileDto>>.Failure(files.Error!);
        }

        IReadOnlyList<BackupFileDto> dtos = files.Value!
            .Select(f => new BackupFileDto(f.FileName, f.FullPath, f.CreatedAt, f.SizeBytes))
            .ToList();

        return Result<IReadOnlyList<BackupFileDto>>.Success(dtos);
    }
}

public sealed record RestoreBackupCommand(string FileName) : IRequest<Result>;

public sealed class RestoreBackupCommandHandler(
    IRepository<BackupSetting> settings,
    IBackupService backupService,
    ICurrentUser currentUser)
    : IRequestHandler<RestoreBackupCommand, Result>
{
    public async Task<Result> Handle(RestoreBackupCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result.Failure("يجب تسجيل الدخول أولاً.");
        }

        if (string.IsNullOrWhiteSpace(request.FileName)
            || request.FileName.Contains("..")
            || request.FileName.IndexOfAny(['/', '\\']) >= 0)
        {
            return Result.Failure("اسم ملف النسخة غير صالح.");
        }

        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        var folder = string.IsNullOrWhiteSpace(setting?.FolderPath)
            ? backupService.GetDefaultFolder()
            : setting!.FolderPath!;

        var fullPath = Path.Combine(folder, request.FileName);

        return await backupService.RestoreBackupAsync(fullPath, ct);
    }
}

public sealed record RunDailyBackupIfDueCommand() : IRequest<Result<bool>>;

public sealed class RunDailyBackupIfDueCommandHandler(IRepository<BackupSetting> settings, BackupRunner runner)
    : IRequestHandler<RunDailyBackupIfDueCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(RunDailyBackupIfDueCommand request, CancellationToken ct)
    {
        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);

        if (setting is not null && !setting.DailyEnabled)
        {
            return Result<bool>.Success(false);
        }

        if (setting?.LastBackupAt is { } last && last.Date >= DateTime.Today)
        {
            return Result<bool>.Success(false);
        }

        var backup = await runner.RunAsync(ct);
        if (!backup.IsSuccess)
        {
            return Result<bool>.Failure(backup.Error!);
        }

        return Result<bool>.Success(true);
    }
}
