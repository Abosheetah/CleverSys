using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.CustomerLedgerModule;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Expenses;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.InventoryAdjustments;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Notifications;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Features.StockTransfers;
using CleverSys.Application.Features.SupplierLedgerModule;
using CleverSys.Application.Features.Suppliers;
using CleverSys.Application.Features.Users;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Entities;
using CleverSys.Shared;

namespace CleverSys.ComponentTests.Support;

public static class TestData
{
    public static LookupOptionDto Lookup(string name = "خيار", string? code = "A01", Guid? id = null) =>
        new(id ?? Guid.NewGuid(), code, name);

    public static LookupsDto Lookups(
        List<LookupOptionDto>? categories = null,
        List<LookupOptionDto>? brands = null,
        List<LookupOptionDto>? currencies = null,
        List<LookupOptionDto>? areas = null,
        List<LookupOptionDto>? warehouses = null,
        List<LookupOptionDto>? units = null,
        List<LookupOptionDto>? expenseTypes = null,
        List<LookupOptionDto>? suppliers = null) =>
        new(
            categories ?? new() { Lookup("أصناف عامة", "C01") },
            brands ?? new() { Lookup("سامسونج", "BR01") },
            currencies ?? new() { Lookup("جنيه مصري", "EGP") },
            areas ?? new() { Lookup("الجيزة", "AR01") },
            warehouses ?? new() { Lookup("المخزن الرئيسي", "WH01") },
            units ?? new() { Lookup("قطعة", null) },
            expenseTypes ?? new() { Lookup("إيجار", null) },
            suppliers ?? new() { Lookup("شركة النور", "S01") });
    public static LookupsDto SingleWarehouse() =>
        Lookups(warehouses: new() { Lookup("المخزن الرئيسي", "WH01") });

    public static ItemUnitDto ItemUnit(
        Guid? id = null,
        decimal conversion = 1m,
        decimal purchaseCost = 10m,
        decimal sellPrice = 20m,
        decimal? finalPrice = null,
        string unitName = "قطعة") =>
        new(id ?? Guid.NewGuid(), Guid.NewGuid(), unitName, conversion, purchaseCost, sellPrice, finalPrice);

    public static ItemListItemDto ItemListItem(
        Guid? id = null,
        string name = "شامبو",
        string code = "1001",
        decimal sellPrice = 20m,
        decimal purchaseCost = 10m,
        decimal available = 50m,
        bool belowDangerLevel = false,
        string? category = "أصناف عامة") =>
        new(id ?? Guid.NewGuid(), code, name, "62910", category, "سامسونج", purchaseCost, sellPrice, null, available, available, belowDangerLevel);

    public static ItemDto Item(
        Guid? id = null,
        string name = "شامبو",
        string code = "1001",
        List<ItemBarcodeDto>? barcodes = null,
        params ItemUnitDto[] units) =>
        new(
            id ?? Guid.NewGuid(),
            code,
            name,
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            null,
            10m,
            20m,
            35m,
            null,
            null,
            null,
            true,
            units.Length > 0 ? units.ToList() : new() { ItemUnit() },
            barcodes ?? new List<ItemBarcodeDto>(),
            new List<ItemStockDto>());

    public static CategoryItemDto Category(string name = "مواد غذائية", string code = "C01", Guid? parentId = null, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), code, name, parentId, null, true);

    public static CategoryCoverDto CategoryCover(string name = "مواد غذائية", int itemCount = 5, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), name, itemCount);

    public static ListBaseDataListDto BaseData(
        List<CategoryItemDto>? categories = null,
        List<LookupOptionDto>? brands = null,
        List<LookupOptionDto>? units = null,
        List<LookupOptionDto>? warehouses = null,
        List<ExpenseTypeOptionDto>? expenseTypes = null,
        List<LookupOptionDto>? areas = null) =>
        new(
            categories ?? new() { Category() },
            brands ?? new() { Lookup("نستله", "BR01") },
            units ?? new() { Lookup("قطعة", null) },
            warehouses ?? new() { Lookup("المخزن الرئيسي", "WH01") },
            expenseTypes ?? new() { ExpenseType() },
            areas ?? new() { Lookup("الجيزة", "AR01") });

    public static ExpenseTypeOptionDto ExpenseType(
        string name = "إيجار",
        Guid? accountId = null,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), name, accountId);

    public static CustomerListItemDto Customer(
        string name = "أحمد",
        string code = "CUS01",
        string company = "شركة النور",
        string type = "Retail",
        bool active = true,
        decimal creditLimit = 1000m,
        decimal balance = 0m) =>
        new(Guid.NewGuid(), code, company, name, type, "01000000000", creditLimit, active, balance);

    public static CustomerDto CustomerDto(
        Guid? id = null,
        string code = "CUS01",
        string company = "شركة النور",
        string name = "أحمد",
        CustomerType type = CustomerType.Retail) =>
        new(id ?? Guid.NewGuid(), code, company, name, type, null,
            new ContactDto("شارع النصر", "الجيزة", "02", "01000000000"), 0m, 1000m, null, null, true);

    public static OpenInvoiceDto OpenInvoice(
        Guid? id = null,
        string number = "INV-2026-01",
        DateTime? date = null,
        decimal remaining = 500m) =>
        new(id ?? Guid.NewGuid(), number, date ?? new DateTime(2026, 9, 14), remaining);

    public static CustomerBalanceDto CustomerBalance(
        Guid? id = null,
        string name = "أحمد",
        decimal total = 1000m,
        decimal unallocated = 0m) =>
        new(id ?? Guid.NewGuid(), name, total, unallocated);

    public static LedgerEntryDto LedgerEntry(
        Guid? id = null,
        DateTime? date = null,
        string reference = "REF-1",
        string description = "سند قبض",
        LedgerEntryType type = LedgerEntryType.Payment,
        decimal debit = 0m,
        decimal credit = 0m,
        decimal runningBalance = 0m,
        bool reconciled = false) =>
        new(id ?? Guid.NewGuid(), date ?? new DateTime(2026, 9, 16), reference, description, type,
            debit, credit, runningBalance, reconciled);

    public static CustomerLedgerDto CustomerLedger(
        string name = "أحمد",
        decimal openingBalance = 0m,
        IEnumerable<LedgerEntryDto>? entries = null,
        decimal finalBalance = 0m) =>
        new(Guid.NewGuid(), name, openingBalance, (entries ?? []).ToList(), finalBalance);

    public static CustomerSummaryDto CustomerSummary(
        decimal totalSales = 0m,
        decimal totalCollections = 0m,
        decimal netBalance = 0m) =>
        new(totalSales, totalCollections, netBalance);

    public static PagedResult<T> PageOf<T>(IEnumerable<T> items, int total = 0) =>
        new(items.ToList(), 1, 50, total == 0 ? items.Count() : total);

    public static SupplierSummaryDto SupplierSummary(
        decimal totalPurchases = 0m,
        decimal totalPayments = 0m,
        decimal netBalance = 0m) =>
        new(totalPurchases, totalPayments, netBalance);

    public static SupplierLedgerDto SupplierLedger(
        string name = "مؤسسة الهدى",
        decimal openingBalance = 0m,
        IEnumerable<LedgerEntryDto>? entries = null,
        decimal finalBalance = 0m) =>
        new(Guid.NewGuid(), name, openingBalance, (entries ?? []).ToList(), finalBalance);

    public static SupplierListItemDto Supplier(
        string name = "مؤسسة الهدى",
        string code = "SUP01",
        string company = "الهدى التجارية",
        string type = "Wholesale",
        bool active = true,
        decimal creditLimit = 5000m,
        decimal balance = 0m) =>
        new(Guid.NewGuid(), code, company, name, type, "0201234567", creditLimit, active, balance);

    public static SupplierDto SupplierDto(
        Guid? id = null,
        string code = "SUP01",
        string company = "الهدى التجارية",
        string name = "مؤسسة الهدى",
        SupplierType type = SupplierType.Local) =>
        new(id ?? Guid.NewGuid(), code, company, name, type, null,
            new ContactDto("ميدان الجيزة", "الجيزة", "02", "0201234567"), 0m, 5000m, null, null, true);

    public static SalesInvoiceListItemDto SalesInvoice(
        string number = "SALE-001",
        PaymentType paymentType = PaymentType.Cash,
        InvoiceStatus status = InvoiceStatus.Posted,
        decimal total = 100m,
        decimal paid = 100m,
        decimal returned = 0m,
        string? customer = null,
        DateTime? date = null) =>
        new(Guid.NewGuid(), number, date ?? new DateTime(2026, 9, 14), customer, "المخزن الرئيسي",
            paymentType, status, total, returned, paid, total - paid - returned, 2);

    public static SalesInvoiceItemDto SalesInvoiceItem(
        Guid? id = null,
        Guid? itemId = null,
        string name = "شامبو",
        string unitName = "قطعة",
        decimal quantity = 2m,
        decimal price = 20m) =>
        new(id ?? Guid.NewGuid(), itemId ?? Guid.NewGuid(), name, unitName,
            quantity, price, price, 0m, price * quantity);

    public static SalesInvoiceDto SalesInvoiceDto(
        DateTime? date = null,
        PaymentType paymentType = PaymentType.Cash,
        InvoiceStatus status = InvoiceStatus.Posted,
        decimal total = 50m,
        decimal paid = 50m,
        decimal returned = 0m,
        Guid? id = null,
        string? customerName = null,
        string? warehouseName = "المخزن الرئيسي",
        Guid? warehouseId = null,
        params SalesInvoiceItemDto[] items) =>
        new(id ?? Guid.NewGuid(), "SALE-100", date ?? new DateTime(2026, 9, 14), null, customerName, warehouseId, warehouseName,
            paymentType, status, total, 0m, 0m, total, returned, paid, 0m, 0m, total - paid - returned,
            items.Length > 0 ? items.ToList() : new List<SalesInvoiceItemDto>());

    public static SalesReturnDto SalesReturn(
        string number = "SR-001",
        PaymentType paymentType = PaymentType.Cash,
        decimal total = 40m,
        string? notes = "تلف أثناء النقل",
        params SalesReturnItemDto[] items) =>
        new(Guid.NewGuid(), number, new DateTime(2026, 9, 14), paymentType, total, notes,
            items.Length > 0 ? items.ToList() : new List<SalesReturnItemDto>());

    public static PurchaseInvoiceListItemDto PurchaseInvoice(
        string number = "PUR-001",
        PaymentType paymentType = PaymentType.Cash,
        InvoiceStatus status = InvoiceStatus.Posted,
        decimal total = 200m,
        decimal paid = 200m,
        string? supplier = null,
        DateTime? date = null) =>
        new(Guid.NewGuid(), number, date ?? new DateTime(2026, 9, 14), supplier, "المخزن الرئيسي",
            paymentType, status, total, paid, total - paid, 0m, 1);

    public static PurchaseInvoiceDto PurchaseInvoiceDto(
        DateTime? date = null,
        PaymentType paymentType = PaymentType.Cash,
        InvoiceStatus status = InvoiceStatus.Posted,
        decimal total = 50m,
        decimal paid = 50m) =>
        new(Guid.NewGuid(), "PUR-100", date ?? new DateTime(2026, 9, 14), null, null, null, null,
            paymentType, status, total, 0m, total, paid, total - paid, new List<PurchaseInvoiceItemDto>());

    public static ExpenseListItemDto Expense(
        string description = "فواتير كهرباء",
        string typeName = "كهرباء",
        decimal amount = 150m,
        DateTime? date = null) =>
        new(Guid.NewGuid(), typeName, date ?? new DateTime(2026, 9, 14), amount, description);

    public static ExpenseDto ExpenseDto(
        string typeName = "كهرباء",
        decimal amount = 150m,
        string? description = "فواتير كهرباء") =>
        new(Guid.NewGuid(), typeName, new DateTime(2026, 9, 14), amount, description, "REC-1");

    public static ShiftDto Shift(
        Guid? id = null,
        Guid? userId = null,
        string cashier = "admin",
        ShiftStatus status = ShiftStatus.Open,
        decimal opening = 500m,
        decimal expected = 500m,
        decimal? counted = null,
        decimal? difference = null,
        DateTime? openedAt = null) =>
        new(
            id ?? Guid.NewGuid(),
            userId ?? Guid.NewGuid(),
            cashier,
            openedAt ?? new DateTime(2026, 9, 14, 9, 0, 0),
            opening,
            null,
            expected,
            counted,
            difference,
            status,
            null);

    public static JournalEntryListItemDto JournalEntry(
        string number = "J-100",
        string description = "قيد افتتاحي",
        decimal debit = 1000m,
        decimal credit = 1000m,
        DateTime? date = null) =>
        new(Guid.NewGuid(), number, date ?? new DateTime(2026, 9, 14), description, true, debit, credit, 2,
            JournalType.General, null, null, null, false, null);

    public static CreateJournalEntryResult JournalEntryResult(
        decimal debit = 1000m, decimal credit = 1000m, DateTime? date = null) =>
        new(Guid.NewGuid(), "J-999", date ?? new DateTime(2026, 9, 14), debit, credit);

    public static TopSellerDto TopSeller(
        string name = "شامبو", decimal quantity = 12m, decimal revenue = 240m) =>
        new(name, quantity, revenue);

    public static AccountListItemDto Account(
        string name = "خزينة",
        string code = "1000",
        AccountType type = AccountType.Asset,
        Guid? parentId = null) =>
        new(Guid.NewGuid(), code, name, type, parentId, null, false, true);

    public static TrialBalanceDto TrialBalance(decimal debit = 5000m, decimal credit = 5000m, params (string Code, string Name, decimal Debit, decimal Credit)[] lines) =>
        new(debit, credit, lines.Select(l => new TrialBalanceLineDto(l.Code, l.Name, l.Debit, l.Credit, l.Debit - l.Credit)).ToList());

    public static DashboardDto Dashboard(
        decimal salesToday = 1000m,
        int countToday = 5,
        decimal salesMonth = 20000m,
        int countMonth = 60,
        decimal returnsMonth = 0m,
        params TopSellerDto[] topSellers) =>
        new(countToday, salesToday, countMonth, salesMonth, returnsMonth, 100m, 800m, 9000m,
            500m, 300m, 2,
            topSellers.Length > 0 ? topSellers.ToList() : new List<TopSellerDto>());

    public static UserDto User(
        Guid? id = null,
        string username = "admin",
        string displayName = "محمد أحمد",
        UserRole role = UserRole.Admin,
        SystemPermission permissions = SystemPermission.None,
        bool active = true) =>
        new(id ?? Guid.NewGuid(), username, displayName, role, permissions, active, DateTime.Now);

    public static InstallmentDto Installment(
        int sequence = 1,
        decimal amount = 20m,
        decimal paid = 0m,
        DateTime? dueDate = null,
        bool? isPaid = null) =>
        // تاريخ الاستحقاق الافتراضي نسبي (مش ثابت) عشان الاختبارات ما تقعش لما التاريخ يعدي.
        new(Guid.NewGuid(), sequence, dueDate ?? DateTime.Today.AddDays(15), amount, paid,
            isPaid ?? paid >= amount, paid >= amount ? DateTime.Today.AddDays(-5) : null);

    public static InstallmentPlanDto InstallmentPlan(
        Guid? id = null,
        Guid? invoiceId = null,
        string invoiceNumber = "SALE-100",
        string? customerName = "أحمد",
        decimal down = 20m,
        decimal financed = 80m,
        decimal totalPaid = 0m,
        bool completed = false,
        params InstallmentDto[] installments) =>
        new(
            id ?? Guid.NewGuid(),
            invoiceId ?? Guid.NewGuid(),
            invoiceNumber,
            customerName,
            new DateTime(2026, 9, 1),
            4,
            down,
            financed,
            totalPaid,
            completed,
            installments.Length > 0
                ? installments.ToList()
                : new List<InstallmentDto>
                {
                    Installment(1, amount: financed / 4),
                    Installment(2, amount: financed / 4),
                    Installment(3, amount: financed / 4),
                    Installment(4, amount: financed / 4),
                });

    public static InstallmentPlanListItemDto InstallmentListItem(
        Guid? id = null,
        string invoiceNumber = "SALE-100",
        string? customerName = "أحمد",
        DateTime? start = null,
        int count = 4,
        decimal down = 20m,
        decimal financed = 80m,
        decimal totalPaid = 0m,
        bool completed = false,
        int paidCount = 0,
        int overdueCount = 0,
        int pendingCount = 4) =>
        new(
            id ?? Guid.NewGuid(),
            Guid.NewGuid(),
            invoiceNumber,
            customerName,
            start ?? new DateTime(2026, 9, 1),
            count,
            down,
            financed,
            totalPaid,
            completed,
            paidCount,
            overdueCount,
            pendingCount);

    public static NotificationDto Notification(
        Guid? id = null,
        string message = "العميل أحمد — غدًا تاريخ سداد قسط رقم 1 من فاتورة SALE-100 (المتبقي 30.00 ج.م.).",
        DateTime? due = null,
        bool isRead = false,
        Guid? customerId = null,
        string? customerName = "أحمد",
        Guid? invoiceId = null,
        string? invoiceNumber = "SALE-100",
        int? sequence = 1) =>
        new(
            id ?? Guid.NewGuid(),
            NotificationKind.InstallmentDue,
            message,
            due ?? new DateTime(2026, 9, 15),
            isRead,
            isRead ? new DateTime(2026, 9, 14) : null,
            new DateTime(2026, 9, 14),
            customerId,
            customerName,
            invoiceId,
            invoiceNumber,
            null,
            sequence,
            null);

    public static NotificationsResult Notifications(params NotificationDto[] items) =>
        new(items.ToList(), items.Count(n => !n.IsRead));

    public static NotificationSettingDto NotificationSettings(
        int leadDays = 1,
        bool whatsAppEnabled = false,
        string? adminNumber = null,
        string? messageTemplate = null,
        bool directEnabled = false,
        WhatsAppProvider provider = WhatsAppProvider.UltraMsg,
        string? instanceId = null,
        string? apiToken = null,
        string? countryCode = null) =>
        new(leadDays, whatsAppEnabled, adminNumber, messageTemplate, directEnabled, provider, instanceId, apiToken, countryCode);

    public static InstallmentDueReportItemDto DueReportItem(
        Guid? planId = null,
        Guid? invoiceId = null,
        string invoiceNumber = "SALE-100",
        string? customerName = "أحمد",
        string? mobile = "01000000000",
        int sequence = 1,
        DateTime? dueDate = null,
        decimal amount = 30m,
        decimal paid = 0m,
        string? status = null) =>
        new(
            planId ?? Guid.NewGuid(),
            invoiceId ?? Guid.NewGuid(),
            invoiceNumber,
            customerName,
            mobile,
            sequence,
            dueDate ?? new DateTime(2026, 9, 15),
            amount,
            paid,
            amount - paid,
            status ?? (paid >= amount ? "مسدّد" : (dueDate ?? new DateTime(2026, 9, 15)) < DateTime.Today ? "متأخر" : "مستحق"));

    public static InstallmentDueReportDto DueReport(params InstallmentDueReportItemDto[] items) =>
        new(items.ToList(), items.Length, items.Sum(i => i.Remaining));

    public static InventoryItemWarehouseDto InventoryItemWarehouse(
        Guid warehouseId,
        decimal qty = 100m,
        decimal available = 100m) =>
        new(warehouseId, qty, available, 0m, 20m);

    public static InventoryItemRowDto InventoryItem(
        Guid? itemId = null,
        string code = "1001",
        string name = "شامبو",
        string unitName = "قطعة",
        params InventoryItemWarehouseDto[] stocks)
    {
        var list = stocks.ToList();
        return new InventoryItemRowDto(itemId ?? Guid.NewGuid(), code, name, unitName,
            list.Sum(s => s.Quantity),
            list.Sum(s => s.AvailableQuantity),
            list);
    }

    public static InventoryWarehouseDto InventoryWarehouse(
        Guid warehouseId,
        string name = "المخزن الرئيسي",
        decimal totalQuantity = 100m,
        decimal totalAvailable = 100m) =>
        new(warehouseId, name, totalQuantity, totalAvailable);

    public static InventoryByWarehouseDto Inventory(params InventoryItemRowDto[] items)
    {
        var warehouses = items
            .SelectMany(i => i.Stocks)
            .Select(s => s.WarehouseId)
            .Distinct()
            .Select(id => InventoryWarehouse(id))
            .ToList();
        return new InventoryByWarehouseDto(DateTime.Now, warehouses, items.ToList());
    }

    public static AdjustmentCatalogItemDto AdjustmentCatalogItem(
        Guid? itemId = null,
        string code = "1001",
        string name = "شامبو",
        decimal quantity = 50m,
        decimal available = 50m,
        decimal purchaseCost = 10m,
        bool isLow = false) =>
        new(itemId ?? Guid.NewGuid(), code, name, quantity, available, purchaseCost, isLow);

    public static InventoryAdjustmentListItemDto AdjustmentLogItem(
        Guid? id = null,
        string number = "ADJ-001",
        StockMovementType type = StockMovementType.PositiveAdjustment,
        decimal total = 100m,
        int itemCount = 2,
        string? warehouseName = "المخزن الرئيسي",
        string? notes = null,
        DateTime? date = null) =>
        new(id ?? Guid.NewGuid(), number, date ?? new DateTime(2026, 9, 14), type, null, warehouseName, total, itemCount, notes, "admin");

    public static InventoryAdjustmentItemDto AdjustmentLineItem(
        Guid? id = null,
        Guid? itemId = null,
        string? itemName = "شامبو",
        decimal quantity = 5m,
        decimal unitCost = 10m) =>
        new(id ?? Guid.NewGuid(), itemId ?? Guid.NewGuid(), itemName, quantity, unitCost, quantity * unitCost);

    public static InventoryAdjustmentDto AdjustmentResult(
        Guid? id = null,
        string number = "ADJ-100",
        StockMovementType type = StockMovementType.PositiveAdjustment,
        decimal total = 50m,
        Guid? warehouseId = null,
        params InventoryAdjustmentItemDto[] items) =>
        new(id ?? Guid.NewGuid(), number, new DateTime(2026, 9, 14), warehouseId ?? Guid.NewGuid(), "المخزن الرئيسي",
            type, null, total, null,
            items.Length > 0 ? items.ToList() : new List<InventoryAdjustmentItemDto>());

    public static StockTransferListItemDto StockTransferLogItem(
        Guid? id = null,
        string number = "ST-001",
        string? fromWarehouse = "المخزن الرئيسي",
        string? toWarehouse = "مخزن الفرع",
        StockTransferStatus status = StockTransferStatus.Draft,
        int itemCount = 2,
        string? notes = null,
        DateTime? date = null) =>
        new(id ?? Guid.NewGuid(), number, date ?? new DateTime(2026, 9, 20), fromWarehouse, toWarehouse, status, StockTransferStatusNames.Name(status), itemCount, notes, "admin");

    public static StockTransferDto StockTransferResult(
        Guid? id = null,
        string number = "ST-100",
        Guid? fromWarehouseId = null,
        Guid? toWarehouseId = null,
        StockTransferStatus status = StockTransferStatus.Draft,
        string? fromWarehouse = "المخزن الرئيسي",
        string? toWarehouse = "مخزن الفرع",
        params StockTransferItemDto[] items) =>
        new(id ?? Guid.NewGuid(), number, new DateTime(2026, 9, 20),
            fromWarehouseId ?? Guid.NewGuid(), fromWarehouse,
            toWarehouseId ?? Guid.NewGuid(), toWarehouse,
            status, null, null, null, null,
            items.Length > 0 ? items.ToList() : new List<StockTransferItemDto>());

    public static StockTransferItemDto StockTransferLineItem(
        Guid? id = null,
        Guid? itemId = null,
        string? itemName = "شامبو",
        decimal quantity = 5m) =>
        new(id ?? Guid.NewGuid(), itemId ?? Guid.NewGuid(), itemName, quantity);

    public static SalesDebitNoteListItemDto DebitNoteListItem(
        string number = "DN-001",
        string? invoiceNumber = null,
        string? customerName = "أحمد",
        decimal total = 50m,
        decimal taxAmount = 0m,
        NoteStatus status = NoteStatus.Posted,
        NoteSettlementState settlement = NoteSettlementState.Open,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), number, new DateTime(2026, 9, 16), invoiceNumber, customerName, total, taxAmount, status, settlement);

    public static SalesCreditNoteListItemDto CreditNoteListItem(
        string number = "CN-001",
        string? invoiceNumber = null,
        string? customerName = "أحمد",
        decimal total = 30m,
        decimal taxAmount = 0m,
        NoteStatus status = NoteStatus.Posted,
        NoteSettlementState settlement = NoteSettlementState.Open,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), number, new DateTime(2026, 9, 17), invoiceNumber, customerName, total, taxAmount, status, settlement);

    public static SalesDebitNoteDto DebitNoteResult(
        string number = "DN-100",
        Guid? settlementJournalEntryId = null,
        NoteStatus status = NoteStatus.Posted,
        NoteSettlementState settlement = NoteSettlementState.Open,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), number, new DateTime(2026, 9, 16), null, null, Guid.NewGuid(), "أحمد", "فروق أسعار",
            50m, 0.14m, 7m, 57m, status, settlement, Guid.NewGuid(), new DateTime(2026, 9, 16), null,
            settlementJournalEntryId, new List<SalesDebitNoteLineDto>());

    public static SalesCreditNoteDto CreditNoteResult(
        string number = "CN-100",
        Guid? settlementJournalEntryId = null,
        NoteStatus status = NoteStatus.Posted,
        NoteSettlementState settlement = NoteSettlementState.Open,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), number, new DateTime(2026, 9, 17), null, null, null, null, Guid.NewGuid(), "أحمد", "خصم تجاري",
            30m, 0.14m, 4.2m, 34.2m, status, settlement, Guid.NewGuid(), new DateTime(2026, 9, 17), null,
            settlementJournalEntryId, new List<SalesCreditNoteLineDto>());

    public static LocalizedTextDto LocalizedText(string language = "ar", string text = "شركة النور") =>
        new(language, text);

    public static CompanyProfileDto CompanyProfile(
        Guid? id = null,
        string primaryLanguage = "ar",
        string name = "شركة النور",
        string? taxReg = "123-456-789",
        PrintTrigger trigger = PrintTrigger.PromptBeforePrint,
        ReceiptTemplateType templateType = ReceiptTemplateType.Thermal58,
        int copies = 1,
        string? legalFooter = "شكراً لتعاملكم معنا",
        string? contactAddress = "شارع النصر",
        IReadOnlyList<string>? enabledLanguages = null) =>
        new(
            id ?? Guid.NewGuid(),
            primaryLanguage,
            enabledLanguages ?? new List<string> { "ar", "en" },
            new List<LocalizedTextDto> { LocalizedText(primaryLanguage, name) },
            legalFooter is null ? new List<LocalizedTextDto>() : new List<LocalizedTextDto> { LocalizedText(primaryLanguage, legalFooter) },
            new List<LocalizedTextDto> { LocalizedText(primaryLanguage, "استبدال خلال 14 يوماً") },
            taxReg ?? string.Empty,
            "CR-001",
            new DateOnly(2025, 1, 1),
            true,
            "IC-77",
            new ContactInfoDto(contactAddress, "الجيزة", "0233333333", "01000000000"),
            new AddressDto("شارع النصر", "خلف البنك", "الجيزة", "الجيزة", "12511", "مصر"),
            null,
            null,
            new PrintConfigurationDto(trigger, templateType, copies),
            1);

    public static BranchDto Branch(
        Guid? id = null,
        string code = "BR01",
        string name = "فرع المهندسين",
        bool active = true,
        string header = "فرع المهندسين — ت:\n02 333 3333",
        Guid? branchProfileId = null,
        string? taxReg = "987-654-321",
        bool withContact = true) =>
        new(
            id ?? Guid.NewGuid(),
            code,
            name,
            active,
            taxReg,
            null,
            withContact ? new ContactInfoDto("26 شارع التحرير", "المهندسين", "02", "01000000000") : null,
            null,
            new List<LocalizedTextDto> { LocalizedText("ar", header) },
            new List<LocalizedTextDto> { LocalizedText("ar", "شكراً لزيارتكم") },
            1);

    public static CompanyProfileBundleDto CompanyProfileBundle(
        CompanyProfileDto? profile = null,
        params BranchDto[] branches) =>
        new(profile ?? CompanyProfile(), branches.ToList());

    public static ReceiptTemplateDto ReceiptTemplate(
        Guid? id = null,
        string name = "إيصال حراري 58 مم",
        ReceiptTemplateType type = ReceiptTemplateType.Thermal58,
        ReceiptEncoding encoding = ReceiptEncoding.EscPos,
        int paperWidthMm = 58,
        int maxCharsPerLine = 32,
        bool isRtl = true,
        long enabledDocs = (long)ReceiptDocumentType.All,
        bool showCustomer = true,
        bool showLogo = false,
        bool showQr = false,
        int copies = 1,
        int version = 1,
        bool isActive = true) =>
        new(
            id ?? Guid.NewGuid(),
            name,
            type,
            encoding,
            paperWidthMm,
            maxCharsPerLine,
            isRtl,
            enabledDocs,
            showLogo,
            showQr,
            true,
            showCustomer,
            true,
            true,
            false,
            copies,
            version,
            isActive,
            true);

    public static PrintJobDto PrintJob(
        Guid? id = null,
        Guid? documentId = null,
        string number = "SALE-100",
        ReceiptDocumentType docType = ReceiptDocumentType.SaleReceipt,
        PrintJobStatus status = PrintJobStatus.Queued,
        int attempts = 0,
        string? lastError = null,
        DateTime? printedAt = null,
        bool isReprint = false,
        Guid? branchId = null,
        string? printerName = null,
        DateTime? createdAt = null) =>
        new(
            id ?? Guid.NewGuid(),
            docType,
            documentId ?? Guid.NewGuid(),
            number,
            Guid.NewGuid(),
            3,
            Guid.NewGuid(),
            2,
            branchId,
            1,
            1,
            printerName,
            isReprint,
            null,
            status,
            attempts,
            lastError,
            printedAt,
            createdAt ?? new DateTime(2026, 9, 14, 10, 30, 0));

    public static PendingPrintJobsDto PendingPrintJobs(
        IReadOnlyList<PrintJobDto>? queued = null,
        IReadOnlyList<PrintJobDto>? failed = null) =>
        new(
            queued ?? new List<PrintJobDto>(),
            failed ?? new List<PrintJobDto>());

    public static PrinterConfigurationDto PrinterConfiguration(
        Guid? id = null,
        string name = "طابعة الملصقات",
        string connectionType = "ZPL",
        string portOrAddress = "localhost",
        int dpi = 203,
        int labelWidth = 104,
        int labelHeight = 38) =>
        new(id ?? Guid.NewGuid(), name, connectionType, portOrAddress, dpi, labelWidth, labelHeight,
            5, 5, 5, 5, 0, 50, 80, true);

    public static LabelTemplateDto LabelTemplate(
        Guid? id = null,
        string name = "ملصق قياسي",
        string description = "قبل الباركود والسعر",
        BarcodeSymbology barcodeType = BarcodeSymbology.Code128,
        bool includePrice = true,
        Guid? printerConfigurationId = null,
        int barcodeHeight = 50,
        bool includeExpiryDate = false,
        bool includeWarehouse = false,
        bool includeLocation = false) =>
        new(id ?? Guid.NewGuid(), name, description, LabelTemplateType.ZPL,
            ReceiptDocumentType.None, printerConfigurationId, 1, includePrice, includeExpiryDate,
            includeWarehouse, includeLocation,
            "barcode,name,price,expiry,warehouse,location", "Arial", 10, false, barcodeHeight, 2,
            barcodeType, 1, true);
}
