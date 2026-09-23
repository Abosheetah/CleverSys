-- =============================================================================
-- 05_purge_verification.sql
-- Clean-Slate Purge Safety Validation
-- الهدف: التحقق بعد عملية المسح الكامل أن كل بيانات المؤسسة أُفرغت فعلياً
-- (ماجستير دي ايه + كل المعاملات) بينما بقيت بنية النظام والإعدادات سليمة.
-- النتائج: أي صف في استعلامات "PURGE-*" = خلل يجب التحقيق قبل بدء بيع اصطناعي.
--          استعلامات النظام (PRESERVE-*) المضمونة يجب أن تُرجع كونت > 0،
--          بينما PRESERVE-OPTIONAL (مناطق/بطاقات/طوابع) الغياب فيها مقبول.
-- تشغيل:  sqlcmd -S .\SQLEXPRESS -d <DbName> -i 05_purge_verification.sql
-- ملاحظة: يُشغَّل عادةً مرحلة "التحقق/الأمان" بعد تنفيذ purge من الشاشة أو الخدمة.
-- =============================================================================
SET NOCOUNT ON;

DECLARE @BatchSizeMed INT = 5000;

-- ---------------------------------------------------------------------------
-- 1) الماجستير دي ايه: يجب أن تكون فارغة تماماً بعد المسح
-- ---------------------------------------------------------------------------
SELECT 'PURGE-PARTIES'           AS CheckId, 'Customers+Suppliers (TPH)' AS Scope, COUNT_BIG(*) AS RowCounts FROM Parties;
SELECT 'PURGE-ITEMS'             AS CheckId, 'Items master'              AS Scope, COUNT_BIG(*) AS RowCounts FROM Items;
SELECT 'PURGE-WAREHOUSES'        AS CheckId, 'Warehouses'                AS Scope, COUNT_BIG(*) AS RowCounts FROM Warehouses;
SELECT 'PURGE-CATEGORIES'        AS CheckId, 'Categories'                AS Scope, COUNT_BIG(*) AS RowCounts FROM Categories;
SELECT 'PURGE-BRANDS'            AS CheckId, 'Brands'                    AS Scope, COUNT_BIG(*) AS RowCounts FROM Brands;
SELECT 'PURGE-UNITS'             AS CheckId, 'UnitOfMeasures'            AS Scope, COUNT_BIG(*) AS RowCounts FROM UnitOfMeasures;
SELECT 'PURGE-ACCOUNTS'          AS CheckId, 'Chart of Accounts'         AS Scope, COUNT_BIG(*) AS RowCounts FROM Accounts;
SELECT 'PURGE-BRANCHES'          AS CheckId, 'Branches'                  AS Scope, COUNT_BIG(*) AS RowCounts FROM Branches;

-- ---------------------------------------------------------------------------
-- 2) المعاملات: يجب أن تكون فارغة تماماً
-- ---------------------------------------------------------------------------
SELECT 'PURGE-JOURNAL'           AS CheckId, 'JournalEntries'                    AS Scope, COUNT_BIG(*) AS RowCounts FROM JournalEntries;
SELECT 'PURGE-JOURNAL-LINES'     AS CheckId, 'JournalEntryLines'                 AS Scope, COUNT_BIG(*) AS RowCounts FROM JournalEntryLines;
SELECT 'PURGE-SALES-INVOICES'    AS CheckId, 'SalesInvoices'                     AS Scope, COUNT_BIG(*) AS RowCounts FROM SalesInvoices;
SELECT 'PURGE-PURCHASE-INVOICES' AS CheckId, 'PurchaseInvoices'                  AS Scope, COUNT_BIG(*) AS RowCounts FROM PurchaseInvoices;
SELECT 'PURGE-SALES-RETURNS'     AS CheckId, 'SalesReturns'                      AS Scope, COUNT_BIG(*) AS RowCounts FROM SalesReturns;
SELECT 'PURGE-PURCHASE-RETURNS'  AS CheckId, 'PurchaseReturns'                   AS Scope, COUNT_BIG(*) AS RowCounts FROM PurchaseReturns;
SELECT 'PURGE-CUST-PAYMENTS'     AS CheckId, 'CustomerPayments'                  AS Scope, COUNT_BIG(*) AS RowCounts FROM CustomerPayments;
SELECT 'PURGE-SUPP-PAYMENTS'     AS CheckId, 'SupplierPayments'                  AS Scope, COUNT_BIG(*) AS RowCounts FROM SupplierPayments;
SELECT 'PURGE-LEDGERS'           AS CheckId, 'CustomerLedgers'                   AS Scope, COUNT_BIG(*) AS RowCounts FROM CustomerLedgers;
SELECT 'PURGE-STOCK-MOVEMENTS'   AS CheckId, 'StockMovements'                    AS Scope, COUNT_BIG(*) AS RowCounts FROM StockMovements;
SELECT 'PURGE-EXPENSES'          AS CheckId, 'Expenses'                          AS Scope, COUNT_BIG(*) AS RowCounts FROM Expenses;
SELECT 'PURGE-SHIFTS'            AS CheckId, 'CashierShifts'                     AS Scope, COUNT_BIG(*) AS RowCounts FROM CashierShifts;
SELECT 'PURGE-INV-ADJUSTMENTS'   AS CheckId, 'InventoryAdjustments'              AS Scope, COUNT_BIG(*) AS RowCounts FROM InventoryAdjustments;

-- ---------------------------------------------------------------------------
-- 3) بنية النظام والإعدادات: يجب أن تُرجع كونت > 0 (لم تمُس)
-- ---------------------------------------------------------------------------
SELECT 'PRESERVE-USERS'          AS CheckId, 'Users / RBAC'                       AS Scope, COUNT_BIG(*) AS RowCounts FROM Users;
SELECT 'PRESERVE-CURRENCIES'     AS CheckId, 'Currencies (EGP base)'              AS Scope, COUNT_BIG(*) AS RowCounts FROM Currencies;
SELECT 'PRESERVE-COMPANY'        AS CheckId, 'CompanyProfiles'                    AS Scope, COUNT_BIG(*) AS RowCounts FROM CompanyProfiles;
SELECT 'PRESERVE-PERIODS'        AS CheckId, 'AccountingPeriodSettings'           AS Scope, COUNT_BIG(*) AS RowCounts FROM AccountingPeriodSettings;
SELECT 'PRESERVE-RECEIPT-TMPL'   AS CheckId, 'ReceiptTemplates'                   AS Scope, COUNT_BIG(*) AS RowCounts FROM ReceiptTemplates;
SELECT 'PRESERVE-NOTIF-SET'      AS CheckId, 'NotificationSettings'               AS Scope, COUNT_BIG(*) AS RowCounts FROM NotificationSettings;
SELECT 'PRESERVE-SCALE-SET'      AS CheckId, 'DigitalScaleSettings'               AS Scope, COUNT_BIG(*) AS RowCounts FROM DigitalScaleSettings;

-- إعدادات اختيارية (تُنشأ عند أول تكوين) — الغياب مقبول في المسح السليم:
-- Areas (دول/مدن)، LabelTemplates، PrinterConfigurations
SELECT 'PRESERVE-OPTIONAL'       AS CheckId, 'Areas/LabelTemplates/Printers'      AS Scope, COUNT_BIG(*) AS RowCounts
FROM   (SELECT COUNT_BIG(*) AS RowCounts FROM Areas
        UNION ALL
        SELECT COUNT_BIG(*) AS RowCounts FROM LabelTemplates
        UNION ALL
        SELECT COUNT_BIG(*) AS RowCounts FROM PrinterConfigurations) AS OptionalPreserved;

-- ---------------------------------------------------------------------------
-- 4) سلامة القيود: القيود التي ما زالت مفعّلة (CHECK) — كل الصفوف = 0 = سليم
--    (أي قيد بحالة 0 = مفعّل فعلاً W/ مكتمل)  => تكون كل النتائج صفرية
-- ---------------------------------------------------------------------------
SELECT 'PURGE-ORPHAN-FK' AS CheckId,
       fk.name           AS ConstraintName,
       OBJECT_NAME(fk.parent_object_id) AS ParentTable,
       OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable
FROM   sys.foreign_keys fk
WHERE  fk.is_disabled = 1 OR fk.is_not_trusted = 1
ORDER  BY ParentTable;

-- ---------------------------------------------------------------------------
-- 5) خلاصة: عدد غير الفارغ في الجداول التنظيمية مقابل السليمة
--    (صف واحد فقط في كل اكستركت)
-- ---------------------------------------------------------------------------
SELECT 'PURGE-SUMMARY' AS CheckId,
       (SELECT COUNT_BIG(*) FROM Parties)
       + (SELECT COUNT_BIG(*) FROM Items)
       + (SELECT COUNT_BIG(*) FROM Warehouses)
       + (SELECT COUNT_BIG(*) FROM Accounts)
       + (SELECT COUNT_BIG(*) FROM JournalEntries)
       + (SELECT COUNT_BIG(*) FROM SalesInvoices)
       + (SELECT COUNT_BIG(*) FROM CustomerPayments) AS OrgRowsRemaining,
       (SELECT COUNT_BIG(*) FROM Users)
       + (SELECT COUNT_BIG(*) FROM Currencies)
       + (SELECT COUNT_BIG(*) FROM CompanyProfiles) AS SystemRowsIntact;