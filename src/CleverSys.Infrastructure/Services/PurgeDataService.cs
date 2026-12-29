using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using CleverSys.Application.Abstractions;
using CleverSys.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// تنفيذ المسح الكامل (Clean-Slate Purge) معتمداً على SQL خام داخل معاملة صريحة واحدة.
///
/// ملاحظات معمارية/فنية مهمة:
/// 1) كل المعرّفات في هذا النظام من نوع UNIQUEIDENTIFIER (وليست IDENTITY)، لذا
///    DBCC CHECKIDENT هو إجراء احتياطي محروس لا أثر له هنا؛ لكن سلاسل الترقيم
///    (S-00001/P-00001/JE-00001 ...) تُشتق تلقائياً من صفوف الجداول في
///    SequentialNumberGenerator، فتستقر على -00001 بعد المسح دون أي تدخل.
/// 2) SQL Server لا يسمح بـ TRUNCATE على جدول تشير إليه مفاتيح خارجية حتى مع
///    NOCHECK CONSTRAINT ALL، لذلك نستخدم DELETE مجمّعاً (TOP N) حسب الترتيب
///    الطوبولوجي الدقيق: الأبناء قبل الآباء.
/// 3) تعطيل القيود عبر NOCHECK لا يتحقق من البيانات؛ عند إعادة التفعيل نستخدم
///    WITH CHECK CHECK CONSTRAINT ALL ليعيد السيرفر التحقق الكامل — أي عملية
///    حذف ناقصة تسقط المعاملة بأكملها (Rollback) بدلاً من إفساد السلامة.
/// 4) العملية تمسح كل بيانات المؤسسة؛ لا تُعاد بيانات فقط — لذلك لن تستدعي
///    DbSeeder هنا (المُهيّئ يعيد إنشاء مستودعات/موارد فقط عند غيابها).
/// </summary>
public sealed class PurgeDataService : IPurgeDataService
{
    private const int BatchSize = 5000;

    private readonly AppDbContext _context;
    private readonly INumberGenerator _numberGenerator;

    public PurgeDataService(AppDbContext context, INumberGenerator numberGenerator)
    {
        _context = context;
        _numberGenerator = numberGenerator;
    }

    /// <summary>
    /// جداول المؤسسة مرتّبة بحيث يُحذف الأبناء قبل الآباء (FKs من نوع Restrict).
    /// الجداول غير المدرَجة هنا محفوظة: Users, Currencies, Areas (الدول/المدن),
    /// CompanyProfiles, AccountingPeriodSettings, ReceiptTemplates,
    /// LabelTemplates, PrinterConfigurations, NotificationSettings,
    /// DigitalScaleSettings, Licenses.
    /// أي جدول جديد بيشاور على جداول المسح لازم يتضاف هنا، وإلا الحذف هيكسر بخطأ FK.
    /// </summary>
    private static readonly string[] PurgeTablesInDeleteOrder =
    [
        // خطوط القيود المحاسبية
        "JournalEntryLines",

        // بنود المعاملات (الأبناء الأعمق)
        "SalesInvoiceItems",
        "SalesReturnItems",
        "SalesDebitNoteItems",
        "SalesCreditNoteItems",
        "PurchaseInvoiceItems",
        "PurchaseReturnItems",
        "InventoryAdjustmentItems",
        "StockTransferLines",

        // توزيعات السندات والأقساط
        "CustomerPaymentAllocations",
        "SupplierPaymentAllocations",
        "PaymentAllocations",
        "Installments",
        "InstallmentPlans",

        // مستندات الردود/الإشعارات (تعتمد على الفواتير)
        "SalesCreditNotes",
        "SalesDebitNotes",
        "SalesReturns",
        "PurchaseReturns",

        // السندات وأرصدة العملاء
        "CustomerLedgers",
        "CustomerPayments",
        "SupplierPayments",

        // الترابط التاريخي/الإشعارات الداخلية والحركات
        "Notifications",
        "StockMovements",
        "InventoryAdjustments",
        "StockTransfers",
        "Expenses",

        // طبقات التكلفة (FIFO) واستهلاكها — الأبناء الأعمق، ولازم قبل الأصناف والمخازن.
        // الجدولان دول كانوا برّه القايمة، فقيودهم فضلت شغالة وحذف الأصناف عمل CASCADE
        // على الطبقات فلاقى الاستهلاك لسه مربوط بيها:
        // FK_InventoryCostConsumptions_InventoryCostLayers_LayerId
        "InventoryCostConsumptions",
        "InventoryCostLayers",

        // بيانات الأصناف التابعة
        "ItemBarcodes",
        "ItemUnits",
        "ItemWarehouseStocks",

        // الفواتير الرئيسية
        "SalesInvoices",
        "PurchaseInvoices",

        // الشرائح والفترات والأرصدة المحاسبية
        "ExpenseTypes",
        "CashierShifts",
        "JournalEntries",

        // الماجستير دي ايه
        "Items",
        "Warehouses",
        "UnitOfMeasures",
        "Brands",
        "Categories",
        "Parties",

        // سجل الطباعة (لقطات مستندات محذوفة)
        "PrintJobs",

        // شجرة الحسابات والافتراضات المالية والفروع (آخرها لأنها مرجعية)
        "FinanceDefaults",
        "Accounts",
        "Branches",
    ];

    public async Task<PurgeReport> PurgeOrganizationDataAsync(
        string pin,
        CancellationToken ct = default)
    {
        if (!IsPinValid(pin))
        {
            throw new InvalidOperationException(
                IsPinConfigured()
                    ? "رمز PIN الخاص بالمسح غير صحيح."
                    : $"رمز المسح غير مضبوط على هذا الجهاز — عيّن المتغير {IPurgeDataService.PurgePinEnvironmentVariable} ثم أعد المحاولة.");
        }

        var deleted = new Dictionary<string, long>(PurgeTablesInDeleteOrder.Length);
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            // 1) تعطيل جميع قيود المفاتيح الخارجية على جداول المسح.
            foreach (var table in PurgeTablesInDeleteOrder)
            {
                await _context.Database.ExecuteSqlRawAsync(
                    $"ALTER TABLE [{table}] NOCHECK CONSTRAINT ALL;", ct);
            }

            // 2) حذف البيانات بالترتيب الطوبولوجي وبشكل مجمّع.
            foreach (var table in PurgeTablesInDeleteOrder)
            {
                var tableTotal = await DeleteTableInBatchesAsync(table, ct);
                deleted[table] = tableTotal;

                // 3) إعادة تعيين قيود الهوية (لا أثر لها على GUID لكنها إجراء وقائي).
                await ResetIdentitySeedIfAnyAsync(table, ct);
            }

            // 4) إعادة تفعيل القيود مع التحقق الكامل من السلامة المرجعية.
            foreach (var table in PurgeTablesInDeleteOrder)
            {
                await _context.Database.ExecuteSqlRawAsync(
                    $"ALTER TABLE [{table}] WITH CHECK CHECK CONSTRAINT ALL;", ct);
            }

            await _numberGenerator.ResetAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        // تنظيف أثر التتبع حتى لا تُسرب الكيانات القديمة بعد المسح.
        _context.ChangeTracker.Clear();

        return new PurgeReport(
            deleted.Values.Sum(),
            deleted,
            await ReadPreservedCountsAsync(ct));
    }

    /// <summary>فحص سلامة مستقل (لا يتطلب PIN) يشغّل المدقّق بعد المسح.</summary>
    public async Task<PurgeVerification> VerifyCleanSlateAsync(CancellationToken ct = default)
    {
        var dirty = new List<string>();
        foreach (var table in PurgeTablesInDeleteOrder)
        {
            if (await CountRowsAsync(table, ct) > 0)
            {
                dirty.Add(table);
            }
        }

        var preserved = await ReadPreservedCountsAsync(ct);
        var guaranteedIntact = GuaranteedPreservedTables
            .Count(t => preserved.TryGetValue(t, out var count) && count > 0);

        return new PurgeVerification(
            IsClean: dirty.Count == 0 && guaranteedIntact == GuaranteedPreservedTables.Length,
            OrgTablesEmptied: PurgeTablesInDeleteOrder.Length - dirty.Count,
            PreservedTablesIntact: guaranteedIntact,
            preserved,
            dirty);
    }

    private async Task<long> DeleteTableInBatchesAsync(string table, CancellationToken ct)
    {
        long total = 0;
        for (;;)
        {
            var batch = await _context.Database.ExecuteSqlRawAsync(
                $"DELETE TOP ({BatchSize}) FROM [{table}];", ct);
            total += batch;
            if (batch < BatchSize)
            {
                return total;
            }
        }
    }

    private async Task ResetIdentitySeedIfAnyAsync(string table, CancellationToken ct)
    {
        await _context.Database.ExecuteSqlRawAsync($"""
            IF COLUMNPROPERTY(OBJECT_ID(N'[{table}]'), 'Id', 'IsIdentity') = 1
            BEGIN
                DBCC CHECKIDENT (N'[{table}]', RESEED, 0);
            END
            """, ct);
    }

    /// <summary>جداول النظام المضمونة الوجود بعد التهيئة الأولى (يغذّيها DbSeeder)
    /// — تُستخدم كبوابة التحقق النهائية: لا يُعتبر المسح سليمًا إلا إذا بقيت جميعها.</summary>
    private static readonly string[] GuaranteedPreservedTables =
    [
        "Users",
        "Currencies",
        "CompanyProfiles",
        "AccountingPeriodSettings",
        "ReceiptTemplates",
        "NotificationSettings",
        "DigitalScaleSettings",
    ];

    /// <summary>إعدادات اختيارية (تُنشأ عند أول تكوين من المستخدم) — تُعرض للتقرير فقط.</summary>
    private static readonly string[] OptionalPreservedTables =
    [
        "Areas",
        "LabelTemplates",
        "PrinterConfigurations",
        "Licenses",
    ];

    private static readonly string[] PreservedTables =
    [.. GuaranteedPreservedTables, .. OptionalPreservedTables];

    private async Task<Dictionary<string, long>> ReadPreservedCountsAsync(CancellationToken ct)
    {
        var counts = new Dictionary<string, long>(PreservedTables.Length);
        foreach (var table in PreservedTables)
        {
            counts[table] = await CountRowsAsync(table, ct);
        }

        return counts;
    }

    private async Task<long> CountRowsAsync(string table, CancellationToken ct)
    {
        var connection = _context.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT_BIG(*) FROM [{table}];";
            var scalar = await command.ExecuteScalarAsync(ct);
            return scalar is null ? 0 : Convert.ToInt64(scalar);
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }

    /// <summary>الرمز المضبوط على الجهاز، أو null لو لم يُضبط.</summary>
    private static string? ConfiguredPin()
    {
        var value = Environment.GetEnvironmentVariable(IPurgeDataService.PurgePinEnvironmentVariable);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static bool IsPinConfigured() => ConfiguredPin() is not null;

    private static bool IsPinValid(string provided)
    {
        var configured = ConfiguredPin();
        if (configured is null || string.IsNullOrEmpty(provided))
        {
            return false;
        }

        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var configuredBytes = Encoding.UTF8.GetBytes(configured);
        return providedBytes.Length == configuredBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, configuredBytes);
    }
}
