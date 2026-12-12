using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Auth;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Infrastructure.Persistence.Seed;

/// <summary>
/// البيانات الأساسية (Seed Data): العملة، المخزن، الوحدات، الحسابات النظامية، مستخدم الأدمن.
/// تُشغَّل عند الإقلاع الأول فقط — كل قسم يُنشأ لو مفقوداً.
/// </summary>
public sealed class DbSeeder
{
    private readonly AppDbContext _context;
    private readonly IPasswordHasher _passwordHasher;

    public DbSeeder(AppDbContext context, IPasswordHasher passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var baseCurrency = await EnsureCurrencyAsync(ct);
        var warehouse = await EnsureWarehouseAsync(ct);
        var unitPiece = await EnsureBaseUnitAsync(ct);
        await EnsureExpenseTypesAsync(ct);
        await EnsureAccountsAsync(baseCurrency, warehouse, ct);
        await EnsureWriteOffAccountAsync(ct);
        await EnsureSalesTaxAndReturnsAccountsAsync(ct);
        await EnsureFinanceDefaultsAsync(ct);
        await EnsureOpeningBalanceAccountAsync(ct);
        await EnsureFinanceDefaultLinksAsync(ct);
        await EnsureAccountingPeriodSettingAsync(ct);
        await EnsureAdminUserAsync(ct);
        await EnsureNotificationSettingsAsync(ct);
        await EnsureDigitalScaleSettingsAsync(ct);
        await EnsureCompanyProfileAsync(ct);
        await EnsureDefaultBranchAsync(ct);
        await EnsureDefaultReceiptTemplatesAsync(ct);
        await EnsureBarcodeLabelDefaultsAsync(ct);
        await _context.SaveChangesAsync(ct);
    }

    private async Task<Currency> EnsureCurrencyAsync(CancellationToken ct)
    {
        var currency = _context.Currencies.FirstOrDefault(c => c.Code == "EGP");
        if (currency is not null)
        {
            return currency;
        }

        currency = Currency.Create("EGP", "جنيه مصري", "ج.م", isBase: true);
        _context.Currencies.Add(currency);
        await _context.SaveChangesAsync(ct);

        return currency;
    }

    private async Task<Warehouse> EnsureWarehouseAsync(CancellationToken ct)
    {
        var warehouse = _context.Warehouses.FirstOrDefault(w => w.Code == "MAIN");
        if (warehouse is not null)
        {
            return warehouse;
        }

        warehouse = Warehouse.Create("MAIN", "المخزن الرئيسي");
        _context.Warehouses.Add(warehouse);
        await _context.SaveChangesAsync(ct);

        return warehouse;
    }

    private async Task<UnitOfMeasure> EnsureBaseUnitAsync(CancellationToken ct)
    {
        var unit = _context.UnitOfMeasures.FirstOrDefault(u => u.Name == "قطعة");
        if (unit is not null)
        {
            return unit;
        }

        var piece = UnitOfMeasure.Create("قطعة", "قطعة", isBaseUnit: true);
        var carton = UnitOfMeasure.Create("كرتونة", "كرتونة");
        var pallet = UnitOfMeasure.Create("بالتة", "بالتة");
        var packet = UnitOfMeasure.Create("باكيت", "باكيت");

        _context.UnitOfMeasures.AddRange(piece, carton, pallet, packet);
        await _context.SaveChangesAsync(ct);
        return piece;
    }

    private async Task EnsureExpenseTypesAsync(CancellationToken ct)
    {
        var names = new[] { "إيجار", "كهرباء", "مياه", "مرتبات", "إنترنت", "صيانة", "أخرى" };
        var missing = names.Where(name => !_context.ExpenseTypes.Any(e => e.Name == name)).ToList();

        foreach (var name in missing)
        {
            _context.ExpenseTypes.Add(ExpenseType.Create(name));
        }

        if (missing.Count > 0)
        {
            await _context.SaveChangesAsync(ct);
        }
    }

    private async Task EnsureAccountsAsync(Currency baseCurrency, Warehouse warehouse, CancellationToken ct)
    {
        if (_context.Accounts.Any())
        {
            return;
        }

        // جذر شجرة الحسابات (System)
        var assets = Account.Create("1000", "الأصول", AccountType.Asset, isSystem: true);
        var liabilities = Account.Create("2000", "الخصوم", AccountType.Liability, isSystem: true);
        var equity = Account.Create("3000", "حقوق الملكية", AccountType.Equity, isSystem: true);
        var revenue = Account.Create("4000", "الإيرادات", AccountType.Revenue, isSystem: true);
        var expenses = Account.Create("5000", "المصروفات", AccountType.Expense, isSystem: true);
        var cogs = Account.Create("6000", "تكلفة البضاعة المباعة", AccountType.Expense, isSystem: true);

        // الأصول
        var cash = CreateChild("1001", "النقدية (خزينة/درج الكاش)", AccountType.Asset, assets);
        var bank = CreateChild("1002", "البنوك", AccountType.Asset, assets);
        var receivables = CreateChild("1003", "ذمم مدينة (عملاء)", AccountType.Asset, assets);
        var inventory = CreateChild("1004", "المخزون", AccountType.Asset, assets);

        // الخصوم
        var payables = CreateChild("2001", "ذمم دائنة (موردون)", AccountType.Liability, liabilities);
        var installmentsPayable = CreateChild("2002", "أقساط تحصيل", AccountType.Liability, liabilities);

        // حقوق الملكية
        var capital = CreateChild("3001", "رأس المال", AccountType.Equity, equity);
        var retained = CreateChild("3002", "الأرباح المحتجزة", AccountType.Equity, equity);
        var openingBalances = CreateChild("3003", "أرصدة افتتاحية", AccountType.Equity, equity);

        // الإيرادات
        var sales = CreateChild("4001", "مبيعات", AccountType.Revenue, revenue);
        var salesDiscount = CreateChild("4002", "خصومات المبيعات", AccountType.Revenue, revenue);
        var otherIncome = CreateChild("4003", "إيرادات أخرى", AccountType.Revenue, revenue);

        // المصروفات
        var opex = CreateChild("5001", "مصروفات عمومية وإدارية", AccountType.Expense, expenses);

        _context.Accounts.AddRange(
            assets, liabilities, equity, revenue, expenses, cogs,
            cash, bank, receivables, inventory,
            payables, installmentsPayable,
            capital, retained, openingBalances,
            sales, salesDiscount, otherIncome,
            opex);

        await _context.SaveChangesAsync(ct);
    }

    private static Account CreateChild(string code, string name, AccountType type, Account parent) =>
        Account.Create(code, name, type, parent.Id);

    /// <summary>
    /// حساب صافي فروق السداد (Write-off) — يُستعمل لترحيل فروق العملات والفروق البسيطة عند تسوية سند القبض.
    /// </summary>
    private async Task EnsureWriteOffAccountAsync(CancellationToken ct)
    {
        if (_context.Accounts.Any(a => a.Code == "5002"))
        {
            return;
        }

        var expenses = _context.Accounts.Where(a => a.Code == "5000").FirstOrDefault();
        if (expenses is null)
        {
            return;
        }

        _context.Accounts.Add(Account.Create("5002", "صافي فروق السداد (Write-off)", AccountType.Expense, expenses.Id));
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// الحسابات الافتراضية المعتمدة في الترحيل التلقائي — تُرصد من مخطط الحسابات المثبت
    /// (النقدية، البنوك، ذمم العملاء...). يُنشأ الصف مرة واحدة فقط.
    /// </summary>
    /// <summary>
    /// يضمن وجود حساب الأرصدة الافتتاحية وربطه بالإعدادات — يعمل على قاعدة موجودة
    /// (ترقية) مش بس على قاعدة جديدة، لأن EnsureAccounts بيرجع فوراً لو فيه حسابات.
    /// </summary>
    private async Task EnsureOpeningBalanceAccountAsync(CancellationToken ct)
    {
        var opening = _context.Accounts.FirstOrDefault(a => a.Code == "3003");
        if (opening is null)
        {
            var equity = _context.Accounts.FirstOrDefault(a => a.Code == "3000");
            if (equity is null)
            {
                return;
            }

            opening = Account.Create("3003", "أرصدة افتتاحية", AccountType.Equity, equity.Id);
            _context.Accounts.Add(opening);
            await _context.SaveChangesAsync(ct);
        }

        var defaults = _context.FinanceDefaults.FirstOrDefault();
        if (defaults is not null && defaults.OpeningBalanceAccountId is null)
        {
            defaults.SetOpeningBalanceAccount(opening.Id);
            await _context.SaveChangesAsync(ct);
        }
    }

    private async Task EnsureFinanceDefaultsAsync(CancellationToken ct)
    {
        if (_context.FinanceDefaults.Any())
        {
            return;
        }

        var cash = _context.Accounts.FirstOrDefault(a => a.Code == "1001");
        var bank = _context.Accounts.FirstOrDefault(a => a.Code == "1002");
        var receivables = _context.Accounts.FirstOrDefault(a => a.Code == "1003");
        var inventory = _context.Accounts.FirstOrDefault(a => a.Code == "1004");
        var payables = _context.Accounts.FirstOrDefault(a => a.Code == "2001");
        var sales = _context.Accounts.FirstOrDefault(a => a.Code == "4001");
        var opex = _context.Accounts.FirstOrDefault(a => a.Code == "5001");
        var writeOff = _context.Accounts.FirstOrDefault(a => a.Code == "5002");
        var cogs = _context.Accounts.FirstOrDefault(a => a.Code == "6000");
        var openingBalances = _context.Accounts.FirstOrDefault(a => a.Code == "3003");

        if (cash is null || bank is null || receivables is null || inventory is null
            || payables is null || sales is null || opex is null || writeOff is null || cogs is null)
        {
            return;
        }

        _context.FinanceDefaults.Add(FinanceDefault.Create(
            cash.Id, bank.Id, receivables.Id, payables.Id,
            sales.Id, cogs.Id, inventory.Id, opex.Id, writeOff.Id,
            openingBalanceAccountId: openingBalances?.Id));

        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// حسابات الضريبة والمردودات اللازمة لإشعارات المدين والدائن.
    /// تُنشأ لو مفقودة — حتى على قواعد بيانات عاملة — تحت أصل الخصوم/الإيرادات.
    /// </summary>
    private async Task EnsureSalesTaxAndReturnsAccountsAsync(CancellationToken ct)
    {
        var liabilities = _context.Accounts.FirstOrDefault(a => a.Code == "2000");
        var revenue = _context.Accounts.FirstOrDefault(a => a.Code == "4000");

        if (liabilities is not null && !_context.Accounts.Any(a => a.Code == "2003"))
        {
            _context.Accounts.Add(Account.Create("2003", "ضريبة المبيعات المستحقة", AccountType.Liability, liabilities.Id));
        }

        if (revenue is not null && !_context.Accounts.Any(a => a.Code == "4004"))
        {
            _context.Accounts.Add(Account.Create("4004", "مردودات ومسموحات المبيعات", AccountType.Revenue, revenue.Id));
        }

        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// يربط حساب الضريبة (2003) وحساب المردودات (4004) بالإعدادات الافتراضية لو كانت الأكواد فارغة.
    /// </summary>
    private async Task EnsureFinanceDefaultLinksAsync(CancellationToken ct)
    {
        var defaults = _context.FinanceDefaults.FirstOrDefault();
        if (defaults is null)
        {
            return;
        }

        var taxAccount = _context.Accounts.FirstOrDefault(a => a.Code == "2003");
        var returnsAccount = _context.Accounts.FirstOrDefault(a => a.Code == "4004");

        if (defaults.OutputTaxAccountId is null && taxAccount is not null)
        {
            defaults.Update(
                defaults.CashAccountId,
                defaults.BankAccountId,
                defaults.ReceivableAccountId,
                defaults.PayableAccountId,
                defaults.RevenueAccountId,
                defaults.CogsAccountId,
                defaults.InventoryAccountId,
                defaults.ExpenseAccountId,
                defaults.WriteOffAccountId,
                taxAccount.Id,
                defaults.SalesReturnsAccountId);
        }

        if (defaults.SalesReturnsAccountId is null && returnsAccount is not null)
        {
            defaults.Update(
                defaults.CashAccountId,
                defaults.BankAccountId,
                defaults.ReceivableAccountId,
                defaults.PayableAccountId,
                defaults.RevenueAccountId,
                defaults.CogsAccountId,
                defaults.InventoryAccountId,
                defaults.ExpenseAccountId,
                defaults.WriteOffAccountId,
                defaults.OutputTaxAccountId,
                returnsAccount.Id);
        }

        await _context.SaveChangesAsync(ct);
    }

    private async Task EnsureAccountingPeriodSettingAsync(CancellationToken ct)
    {
        if (!_context.AccountingPeriodSettings.Any())
        {
            _context.AccountingPeriodSettings.Add(AccountingPeriodSetting.Create(closedThroughDate: null));
            await _context.SaveChangesAsync(ct);
        }
    }

    private async Task EnsureAdminUserAsync(CancellationToken ct)
    {
        var admin = _context.Users.FirstOrDefault(u => u.Username == AuthDefaults.AdminUsername);
        if (admin is not null)
        {
            if (admin.ModifiedAt is null
                && !string.IsNullOrEmpty(admin.PasswordHash)
                && _passwordHasher.Verify("admin123", admin.PasswordHash))
            {
                admin.SetPasswordHash(_passwordHasher.Hash(AuthDefaults.DefaultAdminPassword));
            }

            return;
        }

        var newAdmin = User.Create(
            AuthDefaults.AdminUsername,
            "مدير النظام",
            _passwordHasher.Hash(AuthDefaults.DefaultAdminPassword),
            UserRole.Admin);
        _context.Users.Add(newAdmin);
        await _context.SaveChangesAsync(ct);
    }

    private async Task EnsureNotificationSettingsAsync(CancellationToken ct)
    {
        if (_context.NotificationSettings.Any())
        {
            return;
        }

        var setting = NotificationSetting.Create(NotificationSetting.DefaultLeadDays);
        _context.NotificationSettings.Add(setting);
        await _context.SaveChangesAsync(ct);
    }

    private async Task EnsureDigitalScaleSettingsAsync(CancellationToken ct)
    {
        if (_context.DigitalScaleSettings.Any())
        {
            return;
        }

        _context.DigitalScaleSettings.Add(DigitalScaleSetting.Create());
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// ملف الشركة الافتراضي — صف واحد يُعدَّل من شاشة الإعدادات عند أول تشغيل.
    /// </summary>
    private async Task EnsureCompanyProfileAsync(CancellationToken ct)
    {
        if (_context.CompanyProfiles.Any())
        {
            return;
        }

        var profile = CompanyProfile.Create();
        profile.SetName("ar", "الشركة — عدّل بياناتها من شاشة الإعدادات");
        _context.CompanyProfiles.Add(profile);
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// الفرع الرئيسي الافتراضي وربط المخزن الرئيسي به لحل ترويسة الإيصالات.
    /// </summary>
    private async Task EnsureDefaultBranchAsync(CancellationToken ct)
    {
        if (_context.Branches.Any())
        {
            return;
        }

        var profile = _context.CompanyProfiles.FirstOrDefault();
        if (profile is null)
        {
            return;
        }

        var branch = Branch.Create("MAIN", "الفرع الرئيسي", profile.Id);
        _context.Branches.Add(branch);
        await _context.SaveChangesAsync(ct);

        var mainWarehouse = _context.Warehouses.FirstOrDefault(w => w.Code == "MAIN");
        if (mainWarehouse is not null && mainWarehouse.BranchId is null)
        {
            mainWarehouse.AssignToBranch(branch.Id);
            _context.Warehouses.Update(mainWarehouse);
            await _context.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// القوالب الأربعة القياسية (58/80مم وA4 ضريبية/مبسطة) — تُنشأ مرة واحدة وتُعدَّل لاحقاً من الإعدادات.
    /// </summary>
    private async Task EnsureDefaultReceiptTemplatesAsync(CancellationToken ct)
    {
        if (_context.ReceiptTemplates.Any())
        {
            return;
        }

        _context.ReceiptTemplates.AddRange(
            ReceiptTemplate.Create("إيصال حراري 58مم", ReceiptTemplateType.Thermal58, isSystemTemplate: true),
            ReceiptTemplate.Create("إيصال حراري 80مم", ReceiptTemplateType.Thermal80, isSystemTemplate: true),
            ReceiptTemplate.Create("فاتورة ضريبية A4", ReceiptTemplateType.A4TaxInvoice, isSystemTemplate: true),
            ReceiptTemplate.Create("فاتورة مبسطة A4", ReceiptTemplateType.A4Simplified, isSystemTemplate: true));
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// طابعة الملصقات الافتراضية وملصق باركود قياسي (Code128) — لو خلت جداول إعدادات الباركود.
    /// </summary>
    private async Task EnsureBarcodeLabelDefaultsAsync(CancellationToken ct)
    {
        var printerCreated = false;
        var printer = _context.PrinterConfigurations.FirstOrDefault();
        if (printer is null)
        {
            printer = PrinterConfiguration.Create(
                name: "طابعة ملصقات افتراضية",
                connectionType: "ZPL",
                portOrAddress: "localhost");
            _context.PrinterConfigurations.Add(printer);
            printerCreated = true;
        }

        if (!_context.LabelTemplates.Any())
        {
            var template = LabelTemplate.Create(
                name: "ملصق باركود قياسي",
                description: "قولب قياسي — السعر يُطبع تلقائياً",
                templateType: LabelTemplateType.ZPL,
                printerConfigurationId: printer.Id,
                includePrice: true,
                barcodeType: BarcodeSymbology.Code128);
            _context.LabelTemplates.Add(template);
        }

        if (printerCreated)
        {
            await _context.SaveChangesAsync(ct);
        }
    }
}
