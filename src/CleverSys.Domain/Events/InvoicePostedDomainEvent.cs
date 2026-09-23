using CleverSys.Domain.Common;

namespace CleverSys.Domain.Events;

public sealed record InvoicePostedDomainEvent(
    Guid InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDate) : IDomainEvent;