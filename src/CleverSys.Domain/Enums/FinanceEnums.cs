namespace CleverSys.Domain.Enums;

public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Revenue = 4,
    Expense = 5,
}

public enum ShiftStatus
{
    Open = 1,
    Closed = 2,
}

public enum CustomerPaymentAllocationMode
{
    OnInvoice = 1,
    OnAccount = 2,
}

public enum SupplierPaymentAllocationMode
{
    OnInvoice = 1,
    OnAccount = 2,
}

public enum PaymentStatus
{
    Draft = 0,
    Posted = 1,
    Cancelled = 2,
}

public enum InvoicePaymentState
{
    Unpaid = 0,
    Partial = 1,
    Paid = 2,
}

/// <summary>
/// نوع اليومية المحاسبية (Journal) — كل عملية تجارية ترحِّل قيداً في يوميتها الخاصة.
/// </summary>
public enum JournalType
{
    General = 0,
    Sales = 1,
    Purchases = 2,
    CashReceipts = 3,
    CashPayments = 4,
    Expense = 5,
    SalesReturn = 6,
    PurchaseReturn = 7,
    OpeningBalance = 8,
    Inventory = 9,
    SalesDebitNote = 10,
    SalesCreditNote = 11,
}

/// <summary>
/// نوع المستند المصدر للقيد (Source Document) — يسمح بالربط العكسي من القيد إلى العملية الأصلية
/// ومنع الترحيل المزدوج، على غرار Odoo / ERPNext / Dynamics 365.
/// </summary>
public enum PostingSourceType
{
    SalesInvoice = 1,
    PurchaseInvoice = 2,
    CustomerPayment = 3,
    SupplierPayment = 4,
    Expense = 5,
    SalesReturn = 6,
    PurchaseReturn = 7,
    StockAdjustment = 8,
    OpeningBalance = 9,
    Reversal = 10,
    SalesDebitNote = 12,
    SalesCreditNote = 13,
    SalesDebitNoteSettlement = 14,
    SalesCreditNoteSettlement = 15,
}

public enum UserRole
{
    Admin = 1,
    Manager = 2,
    Cashier = 3,
    Viewer = 4,
}
