# CleverSys — Test Strategy: Financials & Accounting (GL / AP / AR / Taxes)

> Scope: **Financials & Accounting module** — General Ledger (GL), Accounts Payable (AP), Accounts Receivable (AR), Taxes, Periods, and multi-currency. Quality goal: **100% data integrity, strict business-rule enforcement, robust security, seamless UX.**

## 1. Test Layers

| Layer | Project / Location | Framework | Target | Run Command |
|---|---|---|---|---|
| **Unit — Domain** | `tests/CleverSys.Domain.Tests` | xUnit 2.9 | Domain entities & invariants (double-entry, AR/AP state machines, money math) | `dotnet test tests/CleverSys.Domain.Tests` |
| **Component** | `tests/CleverSys.ComponentTests` | bUnit | Blazor pages (Accounts, Trial Balance, Customer Ledger, Payment wizard…), nav policy/RBAC rendering | `dotnet test tests/CleverSys.ComponentTests` |
| **Integration** | `tests/CleverSys.IntegrationTests` | xUnit + real SQL Server + MediatR services | Cross-module flows, `IPostingService`, DB state after execution | `dotnet test tests/CleverSys.IntegrationTests` |
| **DB / Data Integrity** | `tests/sql/audit/*.sql` | T-SQL | Orphans, broken FKs, unbalanced entries, double posting, period/tax controls | `sqlcmd -S .\SQLEXPRESS -d <db> -i tests\sql\audit\NN_*.sql` |
| **Manual / E2E / UAT** | `docs/qa/manual-test-case-matrix.md` | Manual script | Workflows (O2C, P2P), RBAC, print/report rendering, usability | Manual execution |

**Mapping to this repository** (Clean Architecture, Net 10, MAUI Blazor Hybrid):

- There is **no REST API** — "API" = the Application **service layer** (CQRS commands/queries via MediatR + `IPostingService`). The API/E2E suite in `docs/qa/api-e2e-integration-suite.md` is mapped to those commands.
- The GL engine is `JournalEntry` / `JournalEntryLine` (double-entry, `IsBalanced`, `Post`, `Unpost`, `MarkReversed`) + `IPostingService`.
- Taxes: tax *numbers* and e-invoice fields exist (`CompanyProfile.SetTax`); **no VAT computation engine yet** (rate × line) — see Known Findings.

## 2. New Test Assets (delivered with this strategy)

| Asset | Covers |
|---|---|
| `tests/CleverSys.Domain.Tests/GlPostingEdgeCaseTests.cs` | 3-leg entries, off-by-one-cent rejection, 10,000 fractional lines (decimal, no float drift), near-`Decimal.MaxValue`, negative/both-side/zero lines, unpost→repost, double-`Post` contract |
| `tests/CleverSys.Domain.Tests/LedgerReconciliationTests.cs` | CustomerLedger running-balance accumulation, invoice balance identity, credit-note exact settlement, paid-amount clamping on item removal, AP negative-remaining & return-over-total |
| `tests/CleverSys.Domain.Tests/MoneyArithmeticTests.cs` | Line totals, 999 fractional items exact sum, negative qty/price/discount rejection, discount-over-subtotal finding |
| `tests/CleverSys.IntegrationTests/GlPostingIntegrationTests.cs` | `IPostingService` accept/reject + **nothing persisted on failure**, global **trial-balance = zero**, double-posting **known-defect** (skipped) |
| `tests/sql/audit/01_gl_balance_audit.sql` | Unbalanced entries, <2 lines, illegal lines, draft-with-values, trial balance, account distribution |
| `tests/sql/audit/02_referential_integrity.sql` | Orphan lines/accounts/sources, **double-posted sources**, over-allocated payments, orphan allocations & invoice items |
| `tests/sql/audit/03_ar_ap_reconciliation.sql` | AR/AP reconciliation triangles (invoice remaining ↔ party balance ↔ ledger / payments), totals-vs-lines drift |
| `tests/sql/audit/04_period_tax_controls.sql` | Posting into closed periods, tax-number validity, VAT account activity (2003/4004), currency sanity, credit terms, voided-with-posted-entry |

## 3. Known Findings (from the audits above)

| # | Finding | Severity | Recommended action | Where to pin |
|---|---|---|---|---|
| F1 | ~~PostingService لا تمنع الترحيل المزدوج~~ **مُصلَح**: حارس في `PostAsync` (يستعلم `(SourceType,SourceId)` ويعيد فشلاً ناعماً قبل توليد الرقم) + **فهرس فريد جزئي** `(SourceType,SourceId) WHERE SourceId IS NOT NULL` على `JournalEntries` كشبكة أمان قاعدة بيانات. | **Critical** | `Post_SameSourceDocumentTwice_SecondAttemptIsBlocked` (مُفعَّل، يتحقق من Session المنفصلة + العد = 1) | `docs/test-strategy.md` |
| F2 | `JournalEntry.Post()` is idempotent by accident (2nd call silently re-stamps `PostedAt`); not guarded against double-invocation like `MarkReversed`/`AddLine`. | Medium | Add `if (IsPosted) throw` in `Post()`. | `GlPostingEdgeCaseTests.Post_SubmittedTwice_IsIdempotentUnderCurrentContract` (GOLDEN) |
| F3 | **Discount not bounded** by line value: `discountAmount 15` on price `10` → invoice `Total = -5`, `PaymentState = Paid`. | Medium | Validate `discountAmount <= FinalPrice * Quantity` (or `<= SubTotal`) in `SalesInvoiceItem.Create`/recalc + UI guard. | `MoneyArithmeticTests.SalesInvoice_DiscountExceedingSubTotal_ProducesNegativeTotal` (GOLDEN) |
| F4 | **AP negative remaining**: full payment then return on `PurchaseInvoice` → `RemainingAmount = -50` (supplier owes company); no guard / reversal for paid+returned. | Medium | Business rule decision: cap returns to unpaid remainder or create balance-forward receivable entry + GL reversal. | `LedgerReconciliationTests.PurchaseInvoice_FullPayment_ThenReturn_ProducesNegativeRemaining` (GOLDEN) |
| F5 | **No VAT engine** (rate per line / rounding / exempt flags). Only tax number fields exist. | High (feature gap) | Add `TaxLine` rate model; test rounding & per-line tax; tie to accounts `2003`/`4004`; schema guard `CK_Currencies` already present. | Manual matrix rows **TAX-* / GL-14**; SQL `04 §5` |
| F6 | `PostingService` rejects whole entry if *any* line is invalid — good — but post-validation happens **after** `numberGenerator.NextAsync`, burning sequence numbers on failed attempts. | Low | Move `NextAsync` after validation. | — |
| F7 | ~~Cross-posting windows~~ **مُصلَح**: كل مسارات الترحيل (فاتورة بيع/مشتري، إشعار، سداد، مصروف، ترحيل فان، تسويات…) مرّرت عبر `AccountingPeriodSetting.EnsurePostingAllowed` — تُرفض أي عملية بتاريخ ضمن/قبل فترة مقفلة برسالة «مُقفلة». | **Critical** | `AccountingPeriodIntegrationTests` (P7) + SQL `04 §4` | `tests/CleverSys.IntegrationTests/AccountingPeriodIntegrationTests.cs` |
| F8 | ~~قيد غير متزن عند سداد «على الفاتورة» بتخصيص جزئي~~ **مُصلَح**: فرع «فروق السداد» كان يضيف سطراً ثالثاً `Dr/Cr WriteOff` بكامل الفرق عند التخصيص الجزئي → `Dr 600 / Cr 1100` → «القيد غير متزن». أُزيل الفرع: ائتمان ذمم العملاء = كامل المبلغ دائماً، والجزء غير المخصص يبقى رصيداً دائناً ويُطابق لاحقاً عبر `ReconcileCustomerPaymentCommand`. | **Critical** | `CustomerPaymentTests` (إنشاء OnInvoice بتخصيص جزئي + مطابقة) | `src/CleverSys.Application/Features/CustomerPayments/ReconcileCustomerPaymentCommand.cs` |
| F9 | ~~`DbUpdateConcurrencyException` عند مطابقة سند داخله تخصيص~~ **مُصلَح**: إضافة تخصيص جديد عبر التنقل فقط لكيان متتبَّع يُسجَّل بحالة `Modified` بدل `Added` → `UPDATE` بمفتاح غير موجود → «0 row(s) affected». الحل: إضافة صريحة عبر `IRepository<CustomerPaymentAllocation>.Add`. | **Critical** | `CustomerPaymentTests.ReconcilePayment_…` | `src/CleverSys.Application/Features/CustomerPayments/ReconcileCustomerPaymentCommand.cs` |
| F10 | جدولان أثريّان باقيان (بلا مخطط جديد) — documented only as decided: `CashTransaction`, `CustomerLedger`, `PaymentAllocation` marked `[Obsolete]`; `Party.CurrentBalance/UpdateBalance` same. | Info | Keep read/write paths off them; new code must not reference. | `src/CleverSys.Domain/Entities/{CashTransaction,CustomerLedger,PaymentAllocation}.cs` |

## 4. CI / Daily Regime

```bash
# Fast feedback (unit + component, no DB)
dotnet test tests/CleverSys.Domain.Tests
dotnet test tests/CleverSys.ComponentTests

# Full financial regression (needs SQL Server instance)
dotnet test tests/CleverSys.IntegrationTests

# Nightly data-integrity audit vs production snapshot
sqlcmd -S .\SQLEXPRESS -d CleverSys -i tests\sql\audit\01_gl_balance_audit.sql
sqlcmd -S .\SQLEXPRESS -d CleverSys -i tests\sql\audit\02_referential_integrity.sql
sqlcmd -S .\SQLEXPRESS -d CleverSys -i tests\sql\audit\03_ar_ap_reconciliation.sql
sqlcmd -S .\SQLEXPRESS -d CleverSys -i tests\sql\audit\04_period_tax_controls.sql
```

**Exit criteria:** every audit returning `0 rows` except `01 §6` / `04 §5` (informational); F1 fixed + unskipped before first real GL close.

## 5. Coverage Map (Financials)

| Dimension | Unit | Component | Integration | SQL | Manual |
|---|---|---|---|---|---|
| GL double-entry balancing | ✓ (new + existing `JournalEntryTests`) | TrialBalance page ✓ | ✓ `GlPostingIntegrationTests` | `01` | GL-01..GL-07 |
| Multi-currency / taxes | partial (number fields) | CompanyProfile settings page ✓ | — | `04` | TAX-*, CUR-* |
| AR (invoices, ledger, payments) | ✓ (new + existing) | CustomerLedger / PaymentWizard ✓ | ✓ `FinancialCycleIntegrationTests` | `03` | AR-* |
| AP (invoices, supplier payments) | ✓ (new + existing) | Purchases / SupplierNew ✓ | ✓ `FinancialCycleIntegrationTests` | `03` | AP-* |
| RBAC / security | NavPolicy / Permissions page ✓ | ✓ | — | — | SEC-* |
| Print & report rendering | ReceiptRenderer/LabelZpl ✓ | ✓ | — | — | PRT-* |