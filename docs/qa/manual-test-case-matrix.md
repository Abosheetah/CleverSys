# CleverSys — Manual Test Case Matrix — Financials & Accounting

Columns: `Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result`

Workflow maps are at the bottom (P2P = Procure-to-Pay, O2C = Order-to-Cash).
Roles: **Admin**, **Manager**, **Cashier**, **Viewer** — permission flags in `SystemPermission` (UI) and `UserRole` (bounce).

## GL — General Ledger & Journal

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| GL-01 | GL | Create a manual journal entry | Admin; account chart seeded (1000, 2000, 4000…) | Journal → New entry → add one debit leg (100) then one credit leg (80) → Save/Post | **Validation error**: "القيد غير متزن"، no save; blur check keeps both legs visible for correction |
| GL-02 | GL | Post a balanced multi-leg entry (3 legs) | Admin | Add 100 debit to Assets and two credit legs 60 + 40 → Post | Entry posted, number auto-assigned (JE-…), `PostedAt` set, appears in Trial Balance |
| GL-03 | GL | Posting into a closed period | ClosedThroughDate set to today; entry dated yesterday | Try posting an entry dated ≤ closed date | **Blocked** (period posting control); clean Arabic error message |
| GL-04 | GL | Edit a posted entry | Posted entry exists | Open posted journal → try adding/modifying a leg | **Blocked**; "لا يمكن تعديل قيد تم ترحيله" |
| GL-05 | GL | Reverse (storno) a posted entry | Posted entry with lines | Reverse action → confirm | New reversing entry created with reversed signs; source marked `IsReversed`, ReversalEntryId linked; reversing twice blocked |
| GL-06 | GL | Extreme amount keyboard input | Admin | Type `99999999999999999999` (beyond decimal?) in a leg amount | Amount rejected or handled without overflow; entry remains editable and balanced |
| GL-07 | GL | Off-by-one-cent check | Admin | Debit 100 / Credit 99.99 → Post | **Blocked** as unbalanced (1-cent drift) |
| GL-08 | GL | Tab-order & keyboard-only creation | Admin, keyboard-only | Create an entry using only Tab/Shift+Tab/Enter; observe focus order | Focus follows logical LTR order (number → date → lines → buttons); no focus traps; errors announced/visible |
| GL-09 | GL | Audit trail browsing | Admin; entry posted by another user | Open journal detail | CreatedBy/CreatedAt/ModifiedAt visible; number = sequential (JE-…) |

## AP — Accounts Payable / Purchases

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| AP-01 | AP | Create credit purchase invoice | Supplier seeded; warehouse MAIN; item with unit | Purchases → New → supplier, 2 units @ 100 credit → Save (post) | Item stock +2; supplier balance +200; open invoice 200; **auto journal entry created & balanced** (Inventory Dr → Supplier Cr) |
| AP-02 | AP | Pay supplier on account | Posted credit invoice 200 | Supplier Payments → New → 200 cash, mode On-Account → Save | Payment posted; unallocated 200; invoice remains open 200; GL balanced |
| AP-03 | AP | Allocate payment to invoice | Invoice 200, payment 200 unallocated | Payment → Add allocation → select invoice → allocate 200 → reconcile | Invoice remaining 0 → state **Paid**; allocation flagged reconciled; allocation total = amount |
| AP-04 | AP | Over-allocate payment | Payment 100, no open invoices | Allocate 100 to invoice of remaining 50 | **Blocked**: allocation > remaining rejected |
| AP-05 | AP | Return goods after full payment | Invoice 200 paid 200 | Post Purchase Return 50 | Remaining becomes negative (see **F4**); GL shows return entry; product back in stock |
| AP-06 | AP | AP aging report correctness | Mixed paid/unpaid invoices | Reports → Supplier Aging | Aging buckets sum to total open balances; matches SQL audit `03 §5` |

## AR — Accounts Receivable / Sales

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| AR-01 | AR | Credit sale invoice (O2C start) | Customer, item, warehouse | Sales → New → credit invoice 1×100 → Save | Invoice posted; customer balance +100; AR ledger row (Debit 100, RunningBalance 100); **journal Sales balanced** |
| AR-02 | AR | Partial payment then credit note | Invoice 100 (60 paid) | Payments → collect 60; Credit Note → 40 | Remaining 0 → **Paid**; ledger RunningBalance → 0 |
| AR-03 | AR | Payment over remaining | Invoice 100 fully paid | Try RecordPayment 1 | **Blocked**: "إجمالي الدفعات يتجاوز قيمة الفاتورة" |
| AR-04 | AR | Customer statement (كشف حساب) | Several movements | Customer → Ledger → statement range | Running balance chain continuous; last balance = CurrentBalance; matches SQL `03 §3` |
| AR-05 | AR | Remove item after collecting payment | Draft invoice 100, paid 100, draft state | Remove the only line | Totals recalc; PaidAmount clamped to new total (never > Total) |
| AR-06 | AR | Voided invoice GL effect | Void status invoice | Check journal of that invoice | Either entry fully reversed or invoice cannot be voided while posted entry exists (**F6 audit**); SQL `04 §9` clean |
| AR-07 | AR | Reconcile an On-Account payment | `ReconcileCustomerPaymentCommand`; payment with unallocated balance + open invoice with remaining ≥ amount | Customer Payments → choose On-Account payment → Reconcile → select invoice, allocate ≤ unallocated → confirm | Invoice remaining drops by allocated amount; allocation flagged reconciled; unallocated decreases equally; GL balanced (AR credit stays = full payment) |
| AR-08 | AR | Reconcile guards | Payment `Mode == OnInvoice` / amount > unallocated | Try reconcile on an already-allocated 'On Invoice' payment, or enter amount exceeding unallocated | **Blocked** with clean Arabic error («هذا السند مسجل 'على الحساب'…» / يتجاوز غير المخصص) — no partial write, nothing persisted |

## TAX — Taxes & VAT

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| TAX-01 | Tax | Configure tax registration number | Admin; no tax profile | Company Settings → Tax → enter `123-456-789` | Number normalized to `123456789`; saved |
| TAX-02 | Tax | Invalid tax number length | Admin | Enter 4 chars | **Blocked**: length must be ≥ 6 and ≤ 20 |
| TAX-03 | Tax | E-invoice tax fields on invoice print | A4 tax invoice template; VAT number set | Print/re-print invoice | Header contains company name, address, tax number & QR consistent with `CompanyProfile` (`EInvoiceEnabled`) |
| TAX-04 | Tax *PENDING* | Per-line VAT calculation (engine not built — F5) | None yet | Enter sales line 100 @ 14% VAT | Expected: Tax=14, Total=114, split between Revenue and VAT payable (2003); **currently out of scope** — revisit when engine lands |
| TAX-05 | Tax | Exchange rate sanity on multi-currency | Secondary currency with rate | Post invoice in USD @ rate 3.05 | GL base-currency leg = local × rate; no drift vs SQL `04 §6` |

## CUR — Multi-Currency

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| CUR-01 | Currency | Add currency with invalid rate | Admin | Set ExchangeRate = 0 | **Blocked** by DB and UI check (CK_Currencies_ExchangeRate) |
| CUR-02 | Currency | Currency decimal places | Admin | DecimalPlaces = 8 | **Blocked** (allowed 0..6) |

## SEC — Role-Based Access Control (RBAC)

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| SEC-01 | RBAC | Inventory Manager cannot post journals | User with `InventoryAdjustments` only | Try to open Journal/Accounts screen (or strike via URL) | **Blocked**; menu item hidden; route denied; no data leak |
| SEC-02 | RBAC | Inventory Manager cannot view P&L | Same user | Try Reports → P&L / Trial Balance | **Blocked**; `Reports` not granted; either redirected or "no permission" message |
| SEC-03 | RBAC | Cashier limited to POS | Cashier role | Login; review menu | Only QuickSale/Sales; no Customers, Suppliers, Accounts, Users |
| SEC-04 | RBAC | Viewer read-only | Viewer role | View invoice then attempt edit/delete/vacation | Edit actions disabled/absent; approvals blocked |
| SEC-05 | RBAC | Admin override | Admin | Admin on restricted employee account | Admin sees & executes all screens (documented override) |
| SEC-06 | RBAC | Permission matrix export | Any admin | Print current role×screen grid | Matches `SystemPermission` flags exactly (one row per screen) |

## PRT — Print & Report Rendering

| Test ID | Module | Scenario | Prerequisites | Execution Steps | Expected Result |
|---|---|---|---|---|---|
| PRT-01 | Print | Invoice A4 layout integrity | A4 tax template, VAT no., logo set | Print invoice → inspect on paper & PDF | Header (logo, name, address, tax no., QR) aligned; columns align; totals bold; page break clean; no clipped Arabic |
| PRT-02 | Print | Thermal receipt 80mm | Thermal template | Print from POS quick sale | Fits 80mm; company name, footer, return policy, barcode scannable |
| PRT-03 | Print | Voucher print (قبض/صرف) | Customer/Supplier payment | Print voucher | Amount in words correct; currency symbol; Arabic digit alignment; sequential voucher no. |
| PRT-04 | Print | Invoice amount in words | Arabic/French locale | Print invoice with non-integer total | In-words converts cents correctly for 1 decimal/2 decimals; no mismatch with digits |
| PRT-05 | Report | Trial balance / P&L export | Posted period data | Export to PDF/Excel | Dr balances = Cr balances; every account net matches SQL `01 §5/§6`; Excel preserves numeric formatting |
| PRT-06 | Print | Print queue failure handling | Printer offline | Print → simulate offline | Graceful error with retry; print job stays in queue (PrintJobs) with status, no data loss |

## Workflow Maps (E2E/UAT)

**O2C — Order-to-Cash**
1. Sales (credit invoice, stock -1, chance AR +100)
2. Customer ledger movement (Debit 100)
3. Customer payment (cash) → allocation to invoice → invoice Paid → GL: Cash Dr / AR Cr
4. Statement print (PRT-03), reports (PRT-05). → covered by manual AR-01..AR-04 & `FinancialCycleIntegrationTests`.

**P2P — Procure-to-Pay**
1. Purchase (credit invoice, stock +2, AP +200, Purchases journal)
2. Supplier payment (cash) → unallocated or allocated → invoice Paid → GL: AP Dr / Cash Cr
3. Supplier aging (AP-06), returns (AP-05). → covered by manual AP-01..AP-06 & `FinancialCycleIntegrationTests`.

## Sign-off

Run GL-01..GL-09, TAX-01..TAX-03, SEC-01..SEC-03, PRT-01..PRT-03 as the **release gate** for Financials. SQL audits must be `0 rows` (except informational queries) before UAT sign-off.