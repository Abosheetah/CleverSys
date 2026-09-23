-- =============================================================================
-- 02_referential_integrity.sql
-- Referential Integrity & Double-Posting Audit
-- الهدف: اكتشاف السجلات اليتيمة (Orphan)، كسر المفاتيح الأجنبية، والترحيل
-- المزدوج للمستندات المصدرية (Double Posting) — حجر الأساس في سلامة التدقيق.
-- ملاحظة: SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED لتجنب أخذ أقفال
-- أثناء الجرد (اختياري في بيئة إنتاج مزدحمة).
-- =============================================================================
SET NOCOUNT ON;
-- SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

-- ---------------------------------------------------------------------------
-- 1) أطراف قيود تشير إلى حسابات غير موجودة (حساب محذوف/سطر مكسور)
-- ---------------------------------------------------------------------------
SELECT '1-ORPHAN-JOURNAL-LINE-ACCOUNT' AS CheckId, jl.Id, jl.EntryId, jl.AccountId
FROM   JournalEntryLines jl
LEFT   JOIN Accounts a ON a.Id = jl.AccountId
WHERE  a.Id IS NULL;

-- ---------------------------------------------------------------------------
-- 2) أطراف قيود بدون قيد أب (حذف قيد مع بقاء الأطراف)
-- ---------------------------------------------------------------------------
SELECT '2-ORPHAN-JOURNAL-LINE-ENTRY' AS CheckId, jl.Id, jl.EntryId
FROM   JournalEntryLines jl
LEFT   JOIN JournalEntries je ON je.Id = jl.EntryId
WHERE  je.Id IS NULL;

-- ---------------------------------------------------------------------------
-- 3) قيود ترجع لمستندات مصدرية محذوفة (حسب نوع المصدر)
--    لكل نوع في جدوله: أي SourceId بلا تطابق
-- ---------------------------------------------------------------------------
SELECT '3A-ORPHAN-SOURCE-SALES-INVOICE' AS CheckId, je.Id, je.Number, je.SourceId
FROM   JournalEntries je
LEFT   JOIN SalesInvoices si ON si.Id = je.SourceId
WHERE  je.IsDeleted = 0
  AND  je.SourceType = 1          -- PostingSourceType.SalesInvoice
  AND  je.SourceId IS NOT NULL
  AND  si.Id IS NULL;

SELECT '3B-ORPHAN-SOURCE-PURCHASE-INVOICE' AS CheckId, je.Id, je.Number, je.SourceId
FROM   JournalEntries je
LEFT   JOIN PurchaseInvoices pi ON pi.Id = je.SourceId
WHERE  je.IsDeleted = 0
  AND  je.SourceType = 2          -- PostingSourceType.PurchaseInvoice
  AND  je.SourceId IS NOT NULL
  AND  pi.Id IS NULL;

SELECT '3C-ORPHAN-SOURCE-CUSTOMER-PAYMENT' AS CheckId, je.Id, je.Number, je.SourceId
FROM   JournalEntries je
LEFT   JOIN CustomerPayments cp ON cp.Id = je.SourceId
WHERE  je.IsDeleted = 0
  AND  je.SourceType = 3          -- PostingSourceType.CustomerPayment
  AND  je.SourceId IS NOT NULL
  AND  cp.Id IS NULL;

SELECT '3D-ORPHAN-SOURCE-SUPPLIER-PAYMENT' AS CheckId, je.Id, je.Number, je.SourceId
FROM   JournalEntries je
LEFT   JOIN SupplierPayments sp ON sp.Id = je.SourceId
WHERE  je.IsDeleted = 0
  AND  je.SourceType = 4          -- PostingSourceType.SupplierPayment
  AND  je.SourceId IS NOT NULL
  AND  sp.Id IS NULL;

-- ---------------------------------------------------------------------------
-- 4) الترحيل المزدوج: نفس المستند المصدر (نوع + رقم) مرحّل في أكثر من قيد
--    مؤشر حاسم على تلوث الدفاتر — يجب أن يكون عدد كل مجموعة = 1
-- ---------------------------------------------------------------------------
SELECT '4-DOUBLE-POSTED-SOURCE' AS CheckId,
       je.SourceType, je.SourceId, je.SourceNumber, COUNT(*) AS EntryCount,
       STRING_AGG(je.Number, ', ') AS EntryNumbers
FROM   JournalEntries je
WHERE  je.IsDeleted = 0
  AND  je.SourceId IS NOT NULL
GROUP  BY je.SourceType, je.SourceId, je.SourceNumber
HAVING COUNT(*) > 1
ORDER  BY EntryCount DESC;

-- ---------------------------------------------------------------------------
-- 5) تخصيصات سندات قبض/صرف تتجاوز مبلغ السند الأب نفسه (Over-Allocation)
-- ---------------------------------------------------------------------------
SELECT '5A-OVER-ALLOCATED-CUSTOMER-PAYMENT' AS CheckId,
       cp.Number, cp.Id, cp.Amount,
       COALESCE(SUM(cpa.AllocatedAmount), 0) AS AllocatedTotal
FROM   CustomerPayments cp
LEFT   JOIN CustomerPaymentAllocations cpa ON cpa.CustomerPaymentId = cp.Id
WHERE  cp.IsDeleted = 0 AND cp.Status = 1     -- PaymentStatus.Posted
GROUP  BY cp.Number, cp.Id, cp.Amount
HAVING COALESCE(SUM(cpa.AllocatedAmount), 0) > cp.Amount;

SELECT '5B-OVER-ALLOCATED-SUPPLIER-PAYMENT' AS CheckId,
       sp.Number, sp.Id, sp.Amount,
       COALESCE(SUM(spa.AllocatedAmount), 0) AS AllocatedTotal
FROM   SupplierPayments sp
LEFT   JOIN SupplierPaymentAllocations spa ON spa.SupplierPaymentId = sp.Id
WHERE  sp.IsDeleted = 0 AND sp.Status = 1     -- PaymentStatus.Posted
GROUP  BY sp.Number, sp.Id, sp.Amount
HAVING COALESCE(SUM(spa.AllocatedAmount), 0) > sp.Amount;

-- ---------------------------------------------------------------------------
-- 6) تخصيصات تشير إلى فواتير غير موجودة
-- ---------------------------------------------------------------------------
SELECT '6-ORPHAN-CUSTOMER-ALLOCATION-INVOICE' AS CheckId, cpa.Id, cpa.CustomerPaymentId, cpa.SalesInvoiceId
FROM   CustomerPaymentAllocations cpa
LEFT   JOIN SalesInvoices si ON si.Id = cpa.SalesInvoiceId
WHERE  si.Id IS NULL;

SELECT '6B-ORPHAN-SUPPLIER-ALLOCATION-INVOICE' AS CheckId, spa.Id, spa.SupplierPaymentId, spa.PurchaseInvoiceId
FROM   SupplierPaymentAllocations spa
LEFT   JOIN PurchaseInvoices pi ON pi.Id = spa.PurchaseInvoiceId
WHERE  pi.Id IS NULL;

-- ---------------------------------------------------------------------------
-- 7) بنود فاتورة بدون فاتورة أب (كسر Cascade/حذف غير صحيح)
-- ---------------------------------------------------------------------------
SELECT '7-ORPHAN-SALES-INVOICE-ITEM' AS CheckId, sii.Id, sii.InvoiceId
FROM   SalesInvoiceItems sii
LEFT   JOIN SalesInvoices si ON si.Id = sii.InvoiceId
WHERE  si.Id IS NULL;

SELECT '7B-ORPHAN-PURCHASE-INVOICE-ITEM' AS CheckId, pii.Id, pii.InvoiceId
FROM   PurchaseInvoiceItems pii
LEFT   JOIN PurchaseInvoices pi ON pi.Id = pii.InvoiceId
WHERE  pi.Id IS NULL;

-- ---------------------------------------------------------------------------
-- 8) عملاء/موردون ذوو حسابات حركات بلا سجل أساسي (أو العكس)
-- ---------------------------------------------------------------------------
SELECT '8-ORPHAN-CUSTOMER-LEDGER' AS CheckId, cl.Id, cl.CustomerId
FROM   CustomerLedgers cl
LEFT   JOIN Parties p ON p.Id = cl.CustomerId AND p.PartyType = 'Customer' AND p.IsDeleted = 0
WHERE  cl.IsDeleted = 0 AND p.Id IS NULL;