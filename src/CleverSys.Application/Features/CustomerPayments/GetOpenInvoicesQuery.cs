using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.CustomerPayments;

public sealed record GetOpenInvoicesQuery(Guid CustomerId) : IRequest<Result<IReadOnlyList<OpenInvoiceDto>>>;

public sealed class GetOpenInvoicesQueryHandler(IRepository<SalesInvoice> invoices)
    : IRequestHandler<GetOpenInvoicesQuery, Result<IReadOnlyList<OpenInvoiceDto>>>
{
    public async Task<Result<IReadOnlyList<OpenInvoiceDto>>> Handle(GetOpenInvoicesQuery request, CancellationToken ct)
    {
        var openInvoices = await invoices.Query()
            .Where(i => i.CustomerId == request.CustomerId
                        && i.Status == InvoiceStatus.Posted
                        && i.Total + i.DebitNoteAmount - i.PaidAmount - i.ReturnedAmount - i.CreditNoteAmount > 0)
            .OrderBy(i => i.InvoiceDate)
            .Select(i => new OpenInvoiceDto(i.Id, i.Number, i.InvoiceDate, i.Total + i.DebitNoteAmount - i.PaidAmount - i.ReturnedAmount - i.CreditNoteAmount))
            .ToListAsync(ct);

        return Result<IReadOnlyList<OpenInvoiceDto>>.Success(openInvoices);
    }
}