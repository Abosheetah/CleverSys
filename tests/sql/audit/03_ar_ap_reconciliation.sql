-- =============================================================================
-- 03_ar_ap_reconciliation.sql
-- AR (عملاء) / AP (موردون) Reconciliation Audit — المصدر الوحيد = القيود المرحّلة
-- الهدف: مطابقة الأرصدة المشتقة من القيود المرحّلة (محور الشريك على سطور
-- JournalEntryLines) مع الدفاتر المساعدة والفواتير المفتوحة. الانحراف = مؤشر
-- فقدان حركة أو تخصيص خاطئ أو قيد غير متزن.
--
--   AR:  مجموع الفواتير المفتوحة SalesInvoices.RemainingAmount
--        مقابل Σ(Debit - Credit) على سطور ClientId ضمن القيود المرحّلة.
--   AP:  مجموع فواتير الشراء المفتوحة مقابل (-Σ(Debit - Credit)) على SupplierId.
--   GL:  كل قيد مرحّل متزن (ΣDebit = ΣCredit) — صمام الأمان الأخير.
-- =============================================================================
SET NOCOUNT ON;
-- SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

DECLARE @HalfCent decimal(18,2) = 0.005;   -- تسامح 1/2 سنت للتسعير بعملة منزلتين

-- ---------------------------------------------------------------------------
-- 1) AR: فواتير بيع الآجات (Credit/Installment = PaymentType 2/3) — المبلغ المتبقي
--    يجب ألا يقل عن صفر بعد احتساب الدفعيات/المردودات/الإشعارات
-- ---------------------------------------------------------------------------
SELECT '1-NEGATIVE-INVOICE-REMAINING' AS CheckId,
       si.Id, si.Number, si.Total,
       si.PaidAmount, si.ReturnedAmount, si.CreditNoteAmount, si.DebitNoteAmount,
       CAST(si.Total + si.DebitNoteAmount - si.PaidAmount - si.ReturnedAmount - si.CreditNoteAmount AS decimal(18,2)) AS RemainingAmount
FROM   SalesInvoices si
WHERE  si.IsDeleted = 0
  AND  si.Status = 1                                   -- InvoiceStatus.Posted
  AND  (si.Total + si.DebitNoteAmount - si.PaidAmount - si.ReturnedAmount - si.CreditNoteAmount) < -@HalfCent;

-- ---------------------------------------------------------------------------
-- 2) AR: مطابقة إجمالي الفواتير المفتوحة المرحّلة مع مجموع (Debit - Credit)
--    على سطور عميل القيد المرحّل (المصدر الوحيد لرصيد العميل)
-- ---------------------------------------------------------------------------
SELECT '2-AR-INVOICES-VS-JOURNAL-LINES' AS CheckId,
       p.Id AS PartyId, p.Code AS PartyCode, p.Name AS PartyName,
       CAST(COALESCE(openInv.OpenAR, 0) AS decimal(18,2))   AS OpenInvoicesAR,
       CAST(COALESCE(ledger.NetAR, 0)    AS decimal(18,2))  AS LedgerNetAR,
       CAST(COALESCE(openInv.OpenAR,0) - COALESCE(ledger.NetAR,0) AS decimal(18,2)) AS Drift
FROM   Parties p
LEFT   JOIN (SELECT si.CustomerId,
                    SUM(si.Total + si.DebitNoteAmount - si.PaidAmount - si.ReturnedAmount - si.CreditNoteAmount) AS OpenAR
             FROM   SalesInvoices si
             WHERE  si.IsDeleted = 0 AND si.Status = 1
             GROUP  BY si.CustomerId) openInv
       ON openInv.CustomerId = p.Id
LEFT   JOIN (SELECT jl.CustomerId, SUM(jl.Debit - jl.Credit) AS NetAR
             FROM   JournalEntryLines jl
             JOIN   JournalEntries je ON je.Id = jl.EntryId
             WHERE  je.IsDeleted = 0 AND je.IsPosted = 1 AND jl.CustomerId IS NOT NULL
             GROUP  BY jl.CustomerId) ledger
       ON ledger.CustomerId = p.Id
WHERE  p.IsDeleted = 0
  AND  p.PartyType = 'Customer'
  AND  (COALESCE(openInv.OpenAR,0) IS NOT NULL OR COALESCE(ledger.NetAR,0) IS NOT NULL)
  AND  ABS(COALESCE(openInv.OpenAR,0) - COALESCE(ledger.NetAR,0)) > @HalfCent
ORDER  BY Drift DESC;

-- ---------------------------------------------------------------------------
-- 3) AP: مطابقة فواتير الشراء المفتوحة مع سطور القيود المرحّلة على محور المورد
--    (فاتورة المشتريات دائن على محور المورد، السداد مدين — لذلك نقارن بـ -Net)
-- ---------------------------------------------------------------------------
SELECT '3-AP-INVOICES-VS-JOURNAL-LINES' AS CheckId,
       p.Id AS PartyId, p.Code AS PartyCode, p.Name AS PartyName,
       CAST(COALESCE(openInv.OpenAP, 0) AS decimal(18,2))  AS OpenInvoicesAP,
       CAST(-COALESCE(ledger.NetAP, 0)  AS decimal(18,2))  AS JournalNetAP,
       CAST(COALESCE(openInv.OpenAP,0) + COALESCE(ledger.NetAP,0) AS decimal(18,2)) AS Drift
FROM   Parties p
LEFT   JOIN (SELECT pi.SupplierId,
                    SUM(pi.Total - pi.PaidAmount - pi.ReturnedAmount) AS OpenAP
             FROM   PurchaseInvoices pi
             WHERE  pi.IsDeleted = 0 AND pi.Status = 1
             GROUP  BY pi.SupplierId) openInv ON openInv.SupplierId = p.Id
LEFT   JOIN (SELECT jl.SupplierId, SUM(jl.Debit - jl.Credit) AS NetAP
             FROM   JournalEntryLines jl
             JOIN   JournalEntries je ON je.Id = jl.EntryId
             WHERE  je.IsDeleted = 0 AND je.IsPosted = 1 AND jl.SupplierId IS NOT NULL
             GROUP  BY jl.SupplierId) ledger ON ledger.SupplierId = p.Id
WHERE  p.IsDeleted = 0
  AND  p.PartyType = 'Supplier'
  AND  (COALESCE(openInv.OpenAP,0) IS NOT NULL OR COALESCE(ledger.NetAP,0) IS NOT NULL)
  AND  ABS(COALESCE(openInv.OpenAP,0) + COALESCE(ledger.NetAP,0)) > @HalfCent
ORDER  BY Drift DESC;

-- ---------------------------------------------------------------------------
-- 4) GL: كل قيد مرحّل يجب أن يكون متزناً (ΣDebit = ΣCredit) — سلامة محرك الترحيل
-- ---------------------------------------------------------------------------
SELECT '4-GL-ENTRIES-BALANCED' AS CheckId,
       je.Id AS EntryId, je.Number, je.JournalType, je.PostingDate,
       CAST(SUM(jl.Debit) AS decimal(18,2)) AS TotalDebit,
       CAST(SUM(jl.Credit) AS decimal(18,2)) AS TotalCredit,
       CAST(SUM(jl.Debit) - SUM(jl.Credit) AS decimal(18,2)) AS Imbalance
FROM   JournalEntries je
JOIN   JournalEntryLines jl ON jl.EntryId = je.Id
WHERE  je.IsDeleted = 0 AND je.IsPosted = 1
GROUP  BY je.Id, je.Number, je.JournalType, je.PostingDate
HAVING ABS(SUM(jl.Debit) - SUM(jl.Credit)) > @HalfCent;

-- ---------------------------------------------------------------------------
-- 5) AR/AP: جزء القيد على الذمم (محور الشريك) يجب أن يطابق قيمة المستند المصدر
--    (كل فاتورة مبيعات مرحّلة تملك سطر ذمم معلّماً بعميل الفاتورة بالقيمة الصحيحة)
-- ---------------------------------------------------------------------------
SELECT '5-AR-PARTNER-LINE-INTEGRITY' AS CheckId,
       si.Id AS InvoiceId, si.Number,
       CAST(si.Total - si.PaidAmount AS decimal(18,2)) AS ExpectedReceivable,
       CAST(COALESCE(SUM(jl.Debit - jl.Credit), 0) AS decimal(18,2)) AS JournalPartnerNet,
       CAST((si.Total - si.PaidAmount) - COALESCE(SUM(jl.Debit - jl.Credit), 0) AS decimal(18,2)) AS Drift
FROM   SalesInvoices si
LEFT   JOIN JournalEntries je
       ON je.SourceType = 1 AND je.SourceId = si.Id AND je.IsDeleted = 0 AND je.IsPosted = 1
LEFT   JOIN JournalEntryLines jl
       ON jl.EntryId = je.Id AND jl.CustomerId = si.CustomerId
WHERE  si.IsDeleted = 0 AND si.Status = 1 AND si.CustomerId IS NOT NULL
GROUP  BY si.Id, si.Number, si.Total, si.PaidAmount
HAVING ABS((si.Total - si.PaidAmount) - COALESCE(SUM(jl.Debit - jl.Credit), 0)) > @HalfCent;

-- ---------------------------------------------------------------------------
-- 6) AR: فاتورة معلومة تخصيصات أعلى من المتبقي (توازن التخصيص مع الفاتورة)
-- ---------------------------------------------------------------------------
SELECT '6-AR-PAYMENT-ALLOCATIONS-EXCEED-INVOICE' AS CheckId,
       si.Id AS InvoiceId, si.Number,
       CAST(si.Total - si.PaidAmount - si.ReturnedAmount - si.CreditNoteAmount AS decimal(18,2)) AS InvoiceRemaining,
       CAST(COALESCE(SUM(cpa.AllocatedAmount), 0) AS decimal(18,2)) AS AllocatedTotal
FROM   SalesInvoices si
LEFT   JOIN CustomerPaymentAllocations cpa ON cpa.SalesInvoiceId = si.Id
WHERE  si.IsDeleted = 0 AND si.Status = 1
GROUP  BY si.Id, si.Number, si.Total, si.PaidAmount, si.ReturnedAmount, si.CreditNoteAmount
HAVING COALESCE(SUM(cpa.AllocatedAmount), 0) > (si.Total - si.PaidAmount - si.ReturnedAmount - si.CreditNoteAmount) + @HalfCent;

-- ---------------------------------------------------------------------------
-- 7) انعكاس الحساب: قيمة الفواتير المدعن= الإجمالي + الخصم = مجموع البنود
--    SalesInvoices.Total == SUM(بنود): FinalPrice*Quantity - DiscountAmount
-- ---------------------------------------------------------------------------
SELECT '7-AR-INVOICE-TOTAL-VS-LINES' AS CheckId,
       si.Id, si.Number, si.CurrencyId, si.ExchangeRate,
       CAST(si.Total AS decimal(18,2))                                   AS InvoiceTotal,
       CAST(SUM(sii.FinalPrice * sii.Quantity - sii.DiscountAmount) AS decimal(18,2))       AS LinesTotal,
       CAST(si.Total - SUM(sii.FinalPrice * sii.Quantity - sii.DiscountAmount) AS decimal(18,2)) AS Drift
FROM   SalesInvoices si
JOIN   SalesInvoiceItems sii ON sii.InvoiceId = si.Id
WHERE  si.IsDeleted = 0 AND si.Status = 1
GROUP  BY si.Id, si.Number, si.Total, si.CurrencyId, si.ExchangeRate
HAVING ABS(si.Total - SUM(sii.FinalPrice * sii.Quantity - sii.DiscountAmount)) > @HalfCent;

-- ---------------------------------------------------------------------------
-- 8) AP: فواتير الشراء الآجل (Credit) بلا مورد — مخالفة قاعدة العمل
-- ---------------------------------------------------------------------------
SELECT '8-AP-CREDIT-INVOICE-WITHOUT-SUPPLIER' AS CheckId, pi.Id, pi.Number, pi.PaymentType, pi.SupplierId
FROM   PurchaseInvoices pi
WHERE  pi.IsDeleted = 0 AND pi.PaymentType = 2 AND pi.SupplierId IS NULL;