-- =============================================================================
-- 01_gl_balance_audit.sql
-- GL / Double-Entry Integrity Audit
-- الهدف: اكتشاف القيود غير المتزنة، الأطراف غير الصحيحة، والانحراف في
-- ميزان المراجعة. يعمل على قاعدة بيانات CleverSys الفعلية (SQL Server).
-- النتائج: كل صف ناتج = مخالفة حقيقية = يجب التحقيق قبل أي إغلاق فترة.
-- تشغيل:  sqlcmd -S .\SQLEXPRESS -d <DbName> -i 01_gl_balance_audit.sql
-- =============================================================================
SET NOCOUNT ON;

-- ---------------------------------------------------------------------------
-- 1) أكثر من 1% انحراف: قيود يكون فيها مجموع المدين != مجموع الدائن
--    (التسامح 0.005 = صح لتسعير عملة من منزلتين عشريتين)
-- ---------------------------------------------------------------------------
SELECT '1-UNBALANCED-ENTRY' AS CheckId,
       je.Number,
       je.Id,
       je.PostingDate,
       je.JournalType,
       je.IsPosted,
       CAST(SUM(jl.Debit)  AS decimal(28,2)) AS TotalDebit,
       CAST(SUM(jl.Credit) AS decimal(28,2)) AS TotalCredit,
       CAST(SUM(jl.Debit) - SUM(jl.Credit) AS decimal(28,2)) AS Drift
FROM   JournalEntries je
JOIN   JournalEntryLines jl ON jl.EntryId = je.Id
WHERE  je.IsDeleted = 0
GROUP  BY je.Id, je.Number, je.PostingDate, je.JournalType, je.IsPosted
HAVING ABS(SUM(jl.Debit) - SUM(jl.Credit)) > 0.005
ORDER  BY Drift DESC;

-- ---------------------------------------------------------------------------
-- 2) قيود مسجلة بعدد أطراف أقل من 2 (مستحيلة الترحيل، مؤشر فساد أو منطق خاطئ)
-- ---------------------------------------------------------------------------
SELECT '2-ENTRY-WITH-FEWER-THAN-2-LINES' AS CheckId,
       je.Number,
       je.Id,
       COUNT(jl.Id) AS LineCount,
       je.IsPosted
FROM   JournalEntries je
LEFT   JOIN JournalEntryLines jl ON jl.EntryId = je.Id
WHERE  je.IsDeleted = 0
GROUP  BY je.Id, je.Number, je.IsPosted
HAVING COUNT(jl.Id) < 2;

-- ---------------------------------------------------------------------------
-- 3) أطراف مخالفة:
--    أ) قيم سالبة في مدين/دائن
--    ب) طرف مدين ودائن معاً في نفس السطر
--    ج) سطر بلا قيمة (صفر/صفر) يوحي بسطر دخيل
-- ---------------------------------------------------------------------------
SELECT '3A-NEGATIVE-AMOUNT-LINE' AS CheckId, je.Number, jl.Id, jl.Debit, jl.Credit
FROM   JournalEntryLines jl
JOIN   JournalEntries je ON je.Id = jl.EntryId AND je.IsDeleted = 0
WHERE  (jl.Debit < 0 OR jl.Credit < 0);

SELECT '3B-BOTH-SIDES-LINE' AS CheckId, je.Number, jl.Id, jl.Debit, jl.Credit
FROM   JournalEntryLines jl
JOIN   JournalEntries je ON je.Id = jl.EntryId AND je.IsDeleted = 0
WHERE  jl.Debit > 0 AND jl.Credit > 0;

SELECT '3C-ZERO-VALUE-LINE' AS CheckId, je.Number, jl.Id, jl.Debit, jl.Credit
FROM   JournalEntryLines jl
JOIN   JournalEntries je ON je.Id = jl.EntryId AND je.IsDeleted = 0
WHERE  jl.Debit = 0 AND jl.Credit = 0;

-- ---------------------------------------------------------------------------
-- 4) قيدات غير مرحّلة عليها مدخلات/قيم (Draft بقيم — علامة على ترحيل مفقود)
-- ---------------------------------------------------------------------------
SELECT '4-DRAFT-ENTRY-WITH-VALUES' AS CheckId,
       je.Number, je.Id, jer.TotalDebit, jer.TotalCredit
FROM   (SELECT je.Id, SUM(jl.Debit) TotalDebit, SUM(jl.Credit) TotalCredit
        FROM   JournalEntries je
        JOIN   JournalEntryLines jl ON jl.EntryId = je.Id
        GROUP  BY je.Id) jer
JOIN   JournalEntries je ON je.Id = jer.Id
WHERE  je.IsPosted = 0
  AND  je.IsDeleted = 0
  AND  (ABS(jer.TotalDebit) > 0 OR ABS(jer.TotalCredit) > 0);

-- ---------------------------------------------------------------------------
-- 5) ميزان المراجعة العام: مجموع كل المدين == مجموع كل الدائن على مستوى الشركة
--    (يجب أن تكون النتيجة صفاً واحداً صفيره الفرق)
-- ---------------------------------------------------------------------------
SELECT '5-TRIAL-BALANCE' AS CheckId,
       CAST(SUM(jl.Debit)  AS decimal(28,2)) AS GrandDebit,
       CAST(SUM(jl.Credit) AS decimal(28,2)) AS GrandCredit,
       CAST(SUM(jl.Debit) - SUM(jl.Credit) AS decimal(28,2)) AS GrandDrift,
       COUNT(DISTINCT je.Id) AS PostedEntryCount
FROM   JournalEntryLines jl
JOIN   JournalEntries je ON je.Id = jl.EntryId AND je.IsDeleted = 0
WHERE  je.IsPosted = 1;

-- ---------------------------------------------------------------------------
-- 6) قيد منشور بسبب عدد من الأطراف أكبر من صفر لكن نقص طريقه أحد الأطراف
--    (مثال: قيد Sales مسجل على حساب مخزون) — طباعة توزيعات القيود للمراجعة
-- ---------------------------------------------------------------------------
SELECT '6-ENTRY-ACCOUNT-DISTRIBUTION' AS CheckId,
       je.JournalType, a.Code AS AccountCode, a.Name AS AccountName,
       COUNT(jl.Id) AS LineCount,
       CAST(SUM(jl.Debit) AS decimal(28,2))  AS TotalDebit,
       CAST(SUM(jl.Credit) AS decimal(28,2)) AS TotalCredit
FROM   JournalEntries je
JOIN   JournalEntryLines jl ON jl.EntryId = je.Id
JOIN   Accounts a ON a.Id = jl.AccountId AND a.IsDeleted = 0
WHERE  je.IsDeleted = 0 AND je.IsPosted = 1
GROUP  BY je.JournalType, a.Code, a.Name
ORDER  BY je.JournalType, a.Code;