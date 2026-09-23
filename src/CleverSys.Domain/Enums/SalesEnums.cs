namespace CleverSys.Domain.Enums;

public enum PaymentType
{
    Cash = 1,
    Credit = 2,
    Installment = 3,
    Mixed = 4,
}

public enum InvoiceStatus
{
    Draft = 0,
    Posted = 1,
    Void = 2,
}

public enum PaymentMethod
{
    Cash = 1,
    Card = 2,
    BankTransfer = 3,
    Cheque = 4,
}