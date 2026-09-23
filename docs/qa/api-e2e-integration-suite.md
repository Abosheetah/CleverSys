# CleverSys — API / E2E Integration Test Suite (Financials)

CleverSys is a MAUI Blazor Hybrid app: there is **no REST API**. The "API" equivalent is the
Application **service layer** (CQRS commands/queries via MediatR) plus the async posting
engine `IPostingService`. Every command returns `Result<T>` (`IsSuccess` / `Error`), which is
the contract we assert on — think of `Result.Success` ⇔ `HTTP 200`, `Result.Failure` ⇔ `HTTP 4xx`
with a localized message. DB-state assertions are the "database changed after execution" check.

## 1. Service "Endpoints" Under Test

| Area | Command / Query (MediatR) | Returns | Cross-module effect |
|---|---|---|---|
| Sales | `CreateSalesInvoiceCommand` | `Result<SalesInvoice>` | Stock `-qty` (StockMovements), AR ledger +, GL Sale entry |
| Sales | `CreateSalesReturnCommand` | `Result<SalesReturn>` | Stock `+qty`, AR ledger −, GL SalesReturn entry |
| Receivables | `CreateCustomerPaymentCommand` | `Result<CustomerPayment>` | AR ledger −, GL CashReceipts entry, optional allocations |
| Receivables | `ReconcileCustomerPaymentCommand` | `Result<CustomerPaymentDto>` | Invoice remaining −, allocation reconciled, AR credit = full payment amount |
| Receivables | `GetCustomerBalanceQuery` | `Result<CustomerBalanceDto>` | — (read) |
| Purchase | `CreatePurchaseInvoiceCommand` | `Result<PurchaseInvoice>` | Stock `+qty`, AP +, GL Purchase entry |
| Payables | `CreateSupplierPaymentCommand` | `Result<SupplierPayment>` | AP −, GL CashPayments entry |
| GL | `IPostingService.PostAsync(PostJournalEntryRequest)` | `Result<Guid>` | JournalEntry + JournalEntryLines; number series |
| Period | `UpdateAccountingPeriodCommand` / `GetAccountingPeriodQuery` | `Result<...>` | Closed-through gate across every posting path |
| Shift | `OpenShiftCommand` / `GetOpenShiftQuery` | `Result<...>` | POS context |

> The exact command DTOs are in `src/CleverSys.Application/Features/{Sales,Purchases,CustomerPayments,SupplierPayments,Periods}`.
> Test classes: `FinancialCycleIntegrationTests`, `CustomerPaymentTests`,
> `SupplierPaymentTests`, `GlPostingIntegrationTests`, `AccountingPeriodIntegrationTests`.

## 2. Posитive E2E Flows (green path)

### Flow-A: Order-to-Cash (O2C)
```text
CreateSalesInvoiceCommand(credit, 100)          → successful; Status=Posted; Total=100
GetCustomerBalanceQuery                          → TotalBalance=100            (AR increased)
CreateCustomerPaymentCommand(100, Cash, OnAccount) → successful; Amount=100
GetCustomerBalanceQuery                          → TotalBalance=0, TotalUnallocatedPayments=100
JournalEntry(SourceType=CustomerPayment, IsBalanced) == true
```
Pinned by `FinancialCycleIntegrationTests.FullFinancialCycle_ShouldBeConsistent`.

### Flow-B: Procure-to-Pay (P2P)
```text
CreatePurchaseInvoiceCommand(credit, 2 × 100)    → successful; Total=200
GetOpenPurchaseInvoicesQuery(supplier)            → remaining 200
CreateSupplierPaymentCommand(200, Cash)           → Status=Posted; Unallocated=200
JournalEntry(SourceType=SupplierPayment, IsBalanced) == true
```

### Flow-C: GL posting (new — `GlPostingIntegrationTests`)
```csharp
var result = await posting.PostAsync(new PostJournalEntryRequest(
    JournalType.Sales, today, "3LEG", null,
    [ PostingLine(1000, 100, 0), PostingLine(2000, 0, 60), PostingLine(4000, 0, 40) ],
    PostingSourceType.SalesInvoice, sourceId, "SI-GL-001"));
// assert IsSuccess, reload entry: IsPosted, IsBalanced, 3 lines, DebitTotal==CreditTotal==100
```

### Flow-D: Reconcile an On-Account payment (new — `CustomerPaymentTests`)
```text
CreateCustomerPaymentCommand(500, Cash, OnInvoice, allocations=[{invoice 100}]) → Amount=500
JournalEntry(SourceType=CustomerPayment) == balanced (Cr AR = 500; no Write-Off leg)
ReconcileCustomerPaymentCommand(500 → invoice remaining 200) → remaining 0, state Paid
GetCustomerBalanceQuery → TotalBalance=0, TotalUnallocatedPayments=200 (credit carried forward)
```
Pinned by `CustomerPaymentTests.ReconcilePayment_ShouldUpdateInvoiceStatus_AndDecreaseUnallocatedAmount`.

### Flow-E: Closed-period gate (new — `AccountingPeriodIntegrationTests`)
```text
UpdateAccountingPeriodCommand(ClosedThrough = today)
CreateSalesInvoiceCommand(dated today) → Failure (period «مُقفلة») — nothing persisted
CreateJournalEntryCommand(dated today) → Failure — nothing persisted
```

## 3. Negative / Payload-Validation Scenarios

| # | Input | Expected `Result` behavior | Persistence guard |
|---|---|---|---|
| N01 | Journal lines unbalanced (100 / 80) | `Failure("القيد غير متزن…")` | **No JournalEntry row persisted** (assert via sentinel description count = 0) |
| N02 | Negative line (`-1`) | `Failure` | nothing persisted |
| N03 | Single-line entry | `Failure("طرفين")` | nothing |
| N04 | Payment > invoice total (`SetPayment`) | `Failure` / `ArgumentOutOfRange` at domain level | invoice unchanged |
| N05 | Duplicate source posting (same `SourceType+SourceId`) | **Fixed (F1)**: `PostAsync` soft-guard + partial unique index `(SourceType,SourceId)` | 
| N06 | Allocation > invoice remaining | `Failure` | allocation rejected |
| N07 | String payload trimming/normalization | commands coerce; `Result` success with trimmed values | DB check constraints respected |
| N08 | Reconcile on an 'On Invoice' payment (`Mode==OnInvoice`) | `Failure` ("هذا السند مسجل 'على الحساب'…") | no allocation persisted |
| N09 | Reconcile amount > unallocated | `Failure` (يتجاوز غير المخصص) | no allocation persisted; invoice unchanged |

All failures must be **idempotent-safe**: retrying the same request must not mutate balance rows (source-doc dedup is the mechanism — F1).

## 4. DB-State Verification After Each Flow

Run after every E2E flow — the "database state after execution" assertion of the requirement:

```sql
-- (1) every posted entry balanced + global zero drift        → tests/sql/audit/01
-- (2) no orphan lines, no double-posted source               → tests/sql/audit/02
-- (3) AR/AP reconciliation triangles reconciled              → tests/sql/audit/03
-- (4) no posting in closed period, tax profile valid         → tests/sql/audit/04
```

Strictly assert in test code:

```csharp
[Fact] GlobalLedger_AllPostedEntriesBalanced_AndTrialBalanceSumsToZero()
// …posts 3 balanced entries across Sales/CashReceipts/Expense…
// Assert every entry.IsBalanced, totalDebit == totalCredit (flat sum over all lines)
```

## 5. Suggested CI Wiring

```yaml
# GitHub Actions / Azure Pipeline (SQL Server LocalDB\SQLEXPRESS or a service image)
- dotnet test tests/CleverSys.Domain.Tests
- dotnet test tests/CleverSys.ComponentTests
- dotnet test tests/CleverSys.IntegrationTests     # collection "db" rebuilds DB per run
- sqlcmd audit suite (S03)                          # 0-row gates
- gate: fail if tests/sql/audit 01..04 return rows (except informational 01§6 / 04§5)
```

## 6. Data Volume / Soak Recommendations

- Run Flow-A & Flow-B across **10,000 iterations** with random fractional amounts (e.g. `0.01`..`9999.99`) and assert the trial balance stays at 0.00 drift (decimal, no float).
- Insert a burst of 1,000 customer payments with 5 allocations each; assert no over-allocation and ledger chains match running balances (SQL `03 §3` equality).