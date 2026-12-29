using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>
/// تدريب حقيقي على النسخ الاحتياطي والاسترجاع، مش مجرد هجرة:
/// نسخة فعلية بـBACKUP DATABASE على قاعدة CI، ثم استرجاعها لقاعدة مؤقتة باسم جديد،
/// ثم مقارنة عيّنة من الفواتير والأرصدة وطبقة تكلفة واحدة بين القاعدتين.
/// وكمان مسار الفشل: مجلد لا يمكن الكتابة فيه لازم يرجع رسالة واضحة ولا يترك ملف نصف مكتوب محسوبًا كنسخة سليمة.
/// </summary>
[Collection("db")]
public sealed class BackupRestoreIntegrationTests(TestFixture fixture)
{
    private const string InvoicesSql = "SELECT COUNT(*), COALESCE(SUM([Total]), 0) FROM [SalesInvoices]";
    private const string LedgerSql = "SELECT COALESCE(SUM([Debit]), 0), COALESCE(SUM([Credit]), 0) FROM [JournalEntryLines]";
    private const string CostLayerSql = "SELECT TOP 1 [Id], [UnitCost], [RemainingQuantity] FROM [InventoryCostLayers] ORDER BY [ReceivedAt] DESC";

    [Fact]
    public async Task BackupThenRestoreIntoDisposableDatabase_PreservesInvoicesBalancesAndCostLayer()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("BAK"));

        await FinancialTestKit.SellAsync(
            sender,
            parties,
            quantity: 3m,
            unitPrice: 120m,
            PaymentType.Credit,
            paidAmount: 0m,
            customerId: parties.CustomerId);

        var expectedInvoices = await PairAsync(fixture.ConnectionString, InvoicesSql);
        var expectedLedger = await PairAsync(fixture.ConnectionString, LedgerSql);
        var expectedLayer = await CostLayerAsync(fixture.ConnectionString);

        Assert.True(expectedInvoices.First > 0, "مفيش فواتير في قاعدة الاختبار — المقارنة بلا معنى.");

        var folder = Path.Combine(Path.GetTempPath(), "cleversys-backup-drill", Guid.NewGuid().ToString("N"));
        var backupService = scope.ServiceProvider.GetRequiredService<IBackupService>();

        var created = await backupService.CreateBackupAsync(folder);
        Assert.True(created.IsSuccess, created.Error);
        Assert.True(File.Exists(created.Value!.FullPath), "السيرفر رجّع نجاح لكن ملف النسخة مش موجود.");
        Assert.True(created.Value.SizeBytes > 0, "ملف النسخة فاضي.");

        var targetDatabase = $"CleverSys_BackupDrill_{Guid.NewGuid():N}";

        try
        {
            var restore = await backupService.RestoreBackupToNewDatabaseAsync(created.Value.FullPath, targetDatabase);
            Assert.True(restore.IsSuccess, restore.Error);

            var restoredConnection = ConnectionStringFor(targetDatabase);

            Assert.Equal(expectedInvoices, await PairAsync(restoredConnection, InvoicesSql));
            Assert.Equal(expectedLedger, await PairAsync(restoredConnection, LedgerSql));
            Assert.Equal(expectedLayer, await CostLayerAsync(restoredConnection));
        }
        finally
        {
            await DropDatabaseAsync(targetDatabase);
            TryDelete(folder);
        }
    }

    [Fact]
    public async Task BackupIntoAFolderThatCannotBeWritten_ReportsAClearErrorAndCountsNoCopy()
    {
        using var scope = fixture.CreateScope();
        var backupService = scope.ServiceProvider.GetRequiredService<IBackupService>();

        var root = Path.Combine(Path.GetTempPath(), "cleversys-backup-fail", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            // المجلد المطلوب هو في الحقيقة ملف — إنشاء المجلد نفسه يفشل.
            var pathTakenByAFile = Path.Combine(root, "not-a-folder");
            await File.WriteAllTextAsync(pathTakenByAFile, "x");

            var blocked = await backupService.CreateBackupAsync(pathTakenByAFile);

            Assert.False(blocked.IsSuccess);
            Assert.False(string.IsNullOrWhiteSpace(blocked.Error));
            Assert.Empty(Directory.GetFiles(root, "*.bak", SearchOption.AllDirectories));

            // مسار على قرص غير موجود — نفس المتطلب: رسالة واضحة ولا نسخة محسوبة.
            const string missingDrive = @"Q:\cleversys-backup-should-not-exist";
            if (!Directory.Exists(@"Q:\"))
            {
                var missing = await backupService.CreateBackupAsync(missingDrive);

                Assert.False(missing.IsSuccess);
                Assert.False(string.IsNullOrWhiteSpace(missing.Error));
            }

            var listed = await backupService.ListBackupsAsync(root);
            Assert.True(listed.IsSuccess, listed.Error);
            Assert.Empty(listed.Value!);
        }
        finally
        {
            TryDelete(root);
        }
    }

    private string ConnectionStringFor(string database)
        => new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = database }.ConnectionString;

    private static async Task<(long First, decimal Second)> PairAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "الاستعلام رجّع صفًا واحدًا متوقعًا.");
        var first = Convert.ToInt64(reader.GetValue(0));
        var second = Convert.ToDecimal(reader.GetValue(1));
        return (first, second);
    }

    private static async Task<(Guid Id, decimal UnitCost, decimal Remaining)> CostLayerAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(CostLayerSql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "مفيش طبقة تكلفة في القاعدة — المقارنة بلا معنى.");
        return (reader.GetGuid(0), reader.GetDecimal(1), reader.GetDecimal(2));
    }

    private async Task DropDatabaseAsync(string database)
    {
        var masterConnectionString = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = "master",
        }.ConnectionString;

        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            $@"
IF DB_ID(N'{database}') IS NOT NULL
BEGIN
    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{database}];
END;",
            connection);
        await command.ExecuteNonQueryAsync();
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // مجلد مؤقت — فشل التنظيف ما يفشّلش التدريب.
        }
    }
}
