using System.Diagnostics;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Backup;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// نسخ واسترجاع قاعدة بيانات SQL Server عبر BACKUP DATABASE / RESTORE DATABASE.
/// الاسترجاع يتم من اتصال منفصل على master، لأن قاعدة البيانات المستهدفة لا يمكنها
/// تنفيذ استرجاع نفسها.
/// </summary>
public sealed class SqlBackupService(AppDbContext context) : IBackupService
{
    private const string FilePrefix = "CleverSys-";
    private const string FileExtension = ".bak";

    public string GetDefaultFolder()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CleverSys Backup");

    public async Task<Result<BackupFileInfo>> CreateBackupAsync(string folderPath, CancellationToken ct = default)
    {
        try
        {
            var folder = string.IsNullOrWhiteSpace(folderPath) ? GetDefaultFolder() : folderPath.Trim();
            Directory.CreateDirectory(folder);

            var fileName = $"{FilePrefix}{DateTime.Now:yyyyMMdd-HHmmss}{FileExtension}";
            var fullPath = Path.Combine(folder, fileName);

            var database = context.Database.GetDbConnection().Database;
            var sql = $"BACKUP DATABASE {QuoteName(database)} TO DISK = {QuoteString(fullPath)} WITH INIT, CHECKSUM";

            await context.Database.ExecuteSqlRawAsync(sql, ct);

            var info = new FileInfo(fullPath);
            if (!info.Exists || info.Length == 0)
            {
                return Result<BackupFileInfo>.Failure("السيرفر رجّع نجاح لكن ملف النسخة غير موجود على القرص — راجع صلاحيات المجلد وصلاحيات حساب خدمة SQL.");
            }

            return Result<BackupFileInfo>.Success(new BackupFileInfo(fileName, fullPath, info.CreationTime, info.Length));
        }
        catch (Exception ex)
        {
            return Result<BackupFileInfo>.Failure($"تعذر إنشاء النسخة الاحتياطية: {ex.Message}");
        }
    }

    public Task<Result<IReadOnlyList<BackupFileInfo>>> ListBackupsAsync(string folderPath, CancellationToken ct = default)
    {
        try
        {
            var folder = string.IsNullOrWhiteSpace(folderPath) ? GetDefaultFolder() : folderPath.Trim();

            if (!Directory.Exists(folder))
            {
                return Task.FromResult(Result<IReadOnlyList<BackupFileInfo>>.Success([]));
            }

            var files = Directory
                .EnumerateFiles(folder, $"{FilePrefix}*{FileExtension}")
                .Select(path => new FileInfo(path))
                .Where(file => file.Exists)
                .Select(file => new BackupFileInfo(file.Name, file.FullName, file.CreationTime, file.Length))
                .OrderByDescending(file => file.CreatedAt)
                .ToList();

            return Task.FromResult(Result<IReadOnlyList<BackupFileInfo>>.Success(files));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result<IReadOnlyList<BackupFileInfo>>.Failure($"تعذر قراءة مجلد النسخ: {ex.Message}"));
        }
    }

    public async Task<Result<IReadOnlyList<BackupFileInfo>>> ApplyRetentionAsync(
        string folderPath,
        int retentionCount,
        CancellationToken ct = default)
    {
        var listed = await ListBackupsAsync(folderPath, ct);
        if (!listed.IsSuccess)
        {
            return listed;
        }

        var files = listed.Value!;
        var obsolete = BackupRetentionPolicy.SelectForDeletion(files, retentionCount, file => file.CreatedAt);

        var deleted = new List<BackupFileInfo>();

        foreach (var file in obsolete)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                File.Delete(file.FullPath);
                deleted.Add(file);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CleverSys] تعذر حذف نسخة احتياطية قديمة {file.FileName}: {ex.Message}");
            }
        }

        return Result<IReadOnlyList<BackupFileInfo>>.Success(deleted);
    }

    public async Task<Result> RestoreBackupAsync(string fullPath, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
            {
                return Result.Failure("ملف النسخة الاحتياطية غير موجود في المجلد المحدد.");
            }

            var connectionString = context.Database.GetConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return Result.Failure("تعذر قراءة بيانات الاتصال بقاعدة البيانات.");
            }

            var database = context.Database.GetDbConnection().Database;
            var masterConnectionString = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master",
            }.ConnectionString;

            // لازم نقفل اتصالات التطبيق بالقاعدة قبل الاسترجاع.
            SqlConnection.ClearAllPools();

            await using var connection = new SqlConnection(masterConnectionString);
            await connection.OpenAsync(ct);

            try
            {
                await ExecuteAsync(connection, $"ALTER DATABASE {QuoteName(database)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;", ct);
                await ExecuteAsync(connection, $"RESTORE DATABASE {QuoteName(database)} FROM DISK = {QuoteString(fullPath)} WITH REPLACE;", ct);
            }
            finally
            {
                // مهم: إرجاع القاعدة لوضع MULTI_USER حتى لو الاسترجاع فشل،
                // وإلا تفضل محجوزة لمستخدم واحد ويعجز البرنامج عن الاتصال.
                await ExecuteAsync(connection, $"ALTER DATABASE {QuoteName(database)} SET MULTI_USER;", ct);
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"تعذر استرجاع النسخة: {ex.Message}");
        }
    }

    public async Task<Result> RestoreBackupToNewDatabaseAsync(
        string fullPath,
        string targetDatabase,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
            {
                return Result.Failure("ملف النسخة الاحتياطية غير موجود في المجلد المحدد.");
            }

            if (string.IsNullOrWhiteSpace(targetDatabase))
            {
                return Result.Failure("اسم قاعدة البيانات الهدف مطلوب.");
            }

            var connectionString = context.Database.GetConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return Result.Failure("تعذر قراءة بيانات الاتصال بقاعدة البيانات.");
            }

            var masterConnectionString = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master",
            }.ConnectionString;

            await using var connection = new SqlConnection(masterConnectionString);
            await connection.OpenAsync(ct);

            var dataFolder = await ScalarAsync(connection, "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))", ct);
            var logFolder = await ScalarAsync(connection, "SELECT CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(400))", ct);

            if (string.IsNullOrWhiteSpace(dataFolder))
            {
                dataFolder = Path.GetTempPath();
            }

            if (string.IsNullOrWhiteSpace(logFolder))
            {
                logFolder = dataFolder;
            }

            var moves = new List<string>();

            await using (var listCommand = connection.CreateCommand())
            {
                listCommand.CommandText = $"RESTORE FILELISTONLY FROM DISK = {QuoteString(fullPath)}";
                listCommand.CommandTimeout = 0;

                await using var reader = await listCommand.ExecuteReaderAsync(ct);

                while (await reader.ReadAsync(ct))
                {
                    var logicalName = reader.GetString(0);
                    var fileType = reader.GetString(2);
                    var isLog = string.Equals(fileType, "L", StringComparison.OrdinalIgnoreCase);
                    var targetPath = Path.Combine(
                        isLog ? logFolder.Trim() : dataFolder.Trim(),
                        $"{targetDatabase}{(isLog ? ".ldf" : ".mdf")}");

                    moves.Add($"MOVE {QuoteString(logicalName)} TO {QuoteString(targetPath)}");
                }
            }

            if (moves.Count == 0)
            {
                return Result.Failure("تعذر قراءة ملفات النسخة الاحتياطية — الملف غير صالح أو غير مقروء لحساب خدمة SQL.");
            }

            var sql = $"RESTORE DATABASE {QuoteName(targetDatabase)} FROM DISK = {QuoteString(fullPath)} WITH {string.Join(", ", moves)}, REPLACE, RECOVERY";
            await ExecuteAsync(connection, sql, ct);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"تعذر استرجاع النسخة إلى قاعدة جديدة: {ex.Message}");
        }
    }

    private static async Task<string?> ScalarAsync(SqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 0;
        var value = await command.ExecuteScalarAsync(ct);
        return value is null or DBNull ? null : Convert.ToString(value);
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync(ct);
    }

    private static string QuoteName(string name) => "[" + name.Replace("]", "]]") + "]";

    private static string QuoteString(string value) => "N'" + value.Replace("'", "''") + "'";
}
