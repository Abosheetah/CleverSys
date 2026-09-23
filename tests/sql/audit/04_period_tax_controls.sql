-- =============================================================================
-- 04_period_tax_controls.sql
-- Accounting Period, Tax & Policy Controls Audit
-- الهدف: ترحيل داخل فترات مغلقة، سلامة بيانات الضرائب (مطبوعة في QR/الإيصال)،
-- اضبط العملات، وسلامة سياسات الائتمان. هذه الفحوصات تحمي من مستحقات ضريبية
-- خاطئة وقوائم مالية ناقصة عند غلق الفترة.
-- ملاحظة: حتى وصول محرك الضريبة (VAT) المخصص، تُفحص بيانات الضريبة المتوفرة
-- (سجل الشركة الضريبي + الحسابات 2003/4004). بنود VAT المعلقة موثقة في
-- docs/qa/test-strategy.md.
-- =============================================================================
SET NOCOUNT ON;
-- SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

DECLARE @ClosedThrough datetime2 = (SELECT TOP 1 ClosedThroughDate FROM AccountingPeriodSettings WHERE IsDeleted = 0);

-- ---------------------------------------------------------------------------
-- 1) قيود ترحيل بتاريخ سابق أو مساوٍ لتاريخ إغلاق الفترة — نشر داخل فترة مغلقة
--    (لا يجب أن يظهر أي صف في الوضع الطبيعي بعد تشغيل فحص الإغلاق)
-- ---------------------------------------------------------------------------
SELECT '1-POSTED-ENTRY-IN-CLOSED-PERIOD' AS CheckId,
       je.Number, je.Id, je.PostingDate,
       je.PostingDate AS PostedDate,
       @ClosedThrough AS PeriodClosedThrough
FROM   JournalEntries je
WHERE  je.IsDeleted = 0
  AND  je.IsPosted = 1
  AND  @ClosedThrough IS NOT NULL
  AND  je.PostingDate <= @ClosedThrough;

-- ---------------------------------------------------------------------------
-- 2) مستندات (بيع/شراء) ترحيلها بتاريخ داخل فترة مغلقة
-- ---------------------------------------------------------------------------
SELECT '2-POSTED-SALES-INVOICE-IN-CLOSED-PERIOD' AS CheckId, si.Number, si.Id, si.InvoiceDate
FROM   SalesInvoices si
WHERE  si.IsDeleted = 0 AND si.Status = 1
  AND  @ClosedThrough IS NOT NULL
  AND  si.InvoiceDate <= @ClosedThrough;

SELECT '2B-POSTED-PURCHASE-INVOICE-IN-CLOSED-PERIOD' AS CheckId, pi.Number, pi.Id, pi.InvoiceDate
FROM   PurchaseInvoices pi
WHERE  pi.IsDeleted = 0 AND pi.Status = 1
  AND  @ClosedThrough IS NOT NULL
  AND  pi.InvoiceDate <= @ClosedThrough;

-- ---------------------------------------------------------------------------
-- 3) سندات قبض/صرف بتاريخ داخل فترة مغلقة
-- ---------------------------------------------------------------------------
SELECT '3-POSTED-CUSTOMER-PAYMENT-IN-CLOSED-PERIOD' AS CheckId, cp.Number, cp.Id, cp.PaymentDate
FROM   CustomerPayments cp
WHERE  cp.IsDeleted = 0 AND cp.Status = 1
  AND  @ClosedThrough IS NOT NULL
  AND  cp.PaymentDate <= @ClosedThrough;

SELECT '3B-POSTED-SUPPLIER-PAYMENT-IN-CLOSED-PERIOD' AS CheckId, sp.Number, sp.Id, sp.PaymentDate
FROM   SupplierPayments sp
WHERE  sp.IsDeleted = 0 AND sp.Status = 1
  AND  @ClosedThrough IS NOT NULL
  AND  sp.PaymentDate <= @ClosedThrough;

-- ---------------------------------------------------------------------------
-- 4) بيانات الضريبة بالشركة — مفقودة/قصيرة/غير صالحة
--    (رقم السجل الضريبي إلزامي للفاتورة الضريبية A4 وQR)
-- ---------------------------------------------------------------------------
SELECT '4-INVALID-TAX-PROFILE' AS CheckId,
       cp.TaxRegistrationNumber,
       CASE
         WHEN cp.TaxRegistrationNumber IS NULL OR cp.TaxRegistrationNumber = '' THEN 'مفقود'
         WHEN LEN(cp.TaxRegistrationNumber) < 6 THEN 'أقصر من 6'
         ELSE 'صالح'
       END AS TaxNumberState,
       cp.EInvoiceEnabled, cp.TaxAuthorityIssueDate
FROM   CompanyProfiles cp
WHERE  cp.IsDeleted = 0
  AND (cp.TaxRegistrationNumber IS NULL OR cp.TaxRegistrationNumber = '' OR LEN(cp.TaxRegistrationNumber) < 6);

-- ---------------------------------------------------------------------------
-- 5) حالة الحسابات الضريبية النظامية — وجودة حركتها (2003 ضريبة مستحقة،
--    4004 ضريبة مدفوعة/مدخلات). في حالة غياب محرك VAT تُعرض الحركة للمراجعة.
-- ---------------------------------------------------------------------------
SELECT '5-VAT-ACCOUNTS-ACTIVITY' AS CheckId,
       a.Code, a.Name,
       CAST(SUM(jl.Debit)  AS decimal(18,2)) AS TotalDebit,
       CAST(SUM(jl.Credit) AS decimal(18,2)) AS TotalCredit,
       CAST(SUM(jl.Debit) - SUM(jl.Credit) AS decimal(18,2)) AS Balance
FROM   Accounts a
LEFT   JOIN JournalEntryLines jl ON jl.AccountId = a.Id
WHERE  a.Code IN ('2003', '4004') AND a.IsDeleted = 0
GROUP  BY a.Code, a.Name;

-- ---------------------------------------------------------------------------
-- 6) سلامة العملات: سعر صرف غير صالح/صفر/سالب، أو عدد منازل خارج النطاق
--    (قيود DB الجبرية موجودة، لكن ترحيلات المخزون القديمة قد تخالفها)
-- ---------------------------------------------------------------------------
SELECT '6-INVALID-CURRENCY' AS CheckId, c.Code, c.Name, c.ExchangeRate, c.DecimalPlaces
FROM   Currencies c
WHERE  c.IsDeleted = 0
  AND (c.ExchangeRate <= 0 OR c.DecimalPlaces < 0 OR c.DecimalPlaces > 6);

-- ---------------------------------------------------------------------------
-- 7) فواتير بيع/شراء بلا عملة مشار إليها (افتراضياً العملة الأساسية) —
--    تظهر لمراجعة مشتركات ترحيلات متعددة العملات
-- ---------------------------------------------------------------------------
SELECT '7-INVOICE-WITHOUT-CURRENCY' AS CheckId, 'Sales' AS DocType, si.Number, si.Id, si.CurrencyId, si.ExchangeRate
FROM   SalesInvoices si
WHERE  si.IsDeleted = 0 AND si.Status = 1 AND si.CurrencyId IS NULL;

-- ملاحظة: PurchaseInvoices لا يحمل أعمدة عملة في المخطط الحالي (لم تعتمد تعدد
-- العملات للمشتريات بعد) — يُمهَّر فحصها عند إضافة العملات لاحقاً.

-- ---------------------------------------------------------------------------
-- 8) فواتير آجلة/تقسيط (بائع) بلا عميل — مخالفة قاعدة عمل SaleInvoice.Create
-- ---------------------------------------------------------------------------
SELECT '8-AR-CREDIT-INVOICE-WITHOUT-CUSTOMER' AS CheckId, si.Id, si.Number, si.PaymentType, si.CustomerId
FROM   SalesInvoices si
WHERE  si.IsDeleted = 0
  AND  si.PaymentType IN (2, 3)   -- Credit / Installment
  AND  si.CustomerId IS NULL;

-- ---------------------------------------------------------------------------
-- 9) فاتورة مُلغاة (Void) ما زالت مرتبطاً بقيد مرحّل — يجب عكس أثرها في GL
-- ---------------------------------------------------------------------------
SELECT '9-VOIDED-INVOICE-WITH-POSTED-ENTRY' AS CheckId, si.Number, si.Id, je.Number AS EntryNumber, je.Id AS EntryId
FROM   SalesInvoices si
JOIN   JournalEntries je ON je.SourceType = 1 AND je.SourceId = si.Id AND je.IsDeleted = 0 AND je.IsPosted = 1
WHERE  si.IsDeleted = 0 AND si.Status = 2;   -- InvoiceStatus.Void