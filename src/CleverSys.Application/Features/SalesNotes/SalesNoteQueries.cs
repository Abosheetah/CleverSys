using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record ListDebitNotesQuery() : IRequest<Result<IReadOnlyList<SalesDebitNoteListItemDto>>>;

public sealed class ListDebitNotesQueryHandler(IRepository<SalesDebitNote> notes)
    : IRequestHandler<ListDebitNotesQuery, Result<IReadOnlyList<SalesDebitNoteListItemDto>>>
{
    public async Task<Result<IReadOnlyList<SalesDebitNoteListItemDto>>> Handle(ListDebitNotesQuery request, CancellationToken ct)
    {
        var items = await notes.Query()
            .AsNoTracking()
            .OrderByDescending(n => n.NoteDate)
            .Select(n => new SalesDebitNoteListItemDto(
                n.Id,
                n.Number,
                n.NoteDate,
                n.SalesInvoice != null ? n.SalesInvoice.Number : null,
                n.Customer != null ? n.Customer.Name : null,
                n.Total,
                n.TaxAmount,
                n.Status,
                n.SettlementState))
            .ToListAsync(ct);

        return Result<IReadOnlyList<SalesDebitNoteListItemDto>>.Success(items);
    }
}

public sealed record ListCreditNotesQuery() : IRequest<Result<IReadOnlyList<SalesCreditNoteListItemDto>>>;

public sealed class ListCreditNotesQueryHandler(IRepository<SalesCreditNote> notes)
    : IRequestHandler<ListCreditNotesQuery, Result<IReadOnlyList<SalesCreditNoteListItemDto>>>
{
    public async Task<Result<IReadOnlyList<SalesCreditNoteListItemDto>>> Handle(ListCreditNotesQuery request, CancellationToken ct)
    {
        var items = await notes.Query()
            .AsNoTracking()
            .OrderByDescending(n => n.NoteDate)
            .Select(n => new SalesCreditNoteListItemDto(
                n.Id,
                n.Number,
                n.NoteDate,
                n.SalesInvoice != null ? n.SalesInvoice.Number : null,
                n.Customer != null ? n.Customer.Name : null,
                n.Total,
                n.TaxAmount,
                n.Status,
                n.SettlementState))
            .ToListAsync(ct);

        return Result<IReadOnlyList<SalesCreditNoteListItemDto>>.Success(items);
    }
}

/// <summary>يقرأ إشعاراً واحداً ببياناته الأساسية — يحتاجه مسار الطباعة الذي يحمل معرّف الإشعار.</summary>
public sealed record GetSalesDebitNoteQuery(Guid DebitNoteId) : IRequest<Result<SalesDebitNoteListItemDto>>;

public sealed class GetSalesDebitNoteQueryHandler(IRepository<SalesDebitNote> notes)
    : IRequestHandler<GetSalesDebitNoteQuery, Result<SalesDebitNoteListItemDto>>
{
    public async Task<Result<SalesDebitNoteListItemDto>> Handle(GetSalesDebitNoteQuery request, CancellationToken ct)
    {
        var item = await notes.Query()
            .AsNoTracking()
            .Where(n => n.Id == request.DebitNoteId && !n.IsDeleted)
            .Select(n => new SalesDebitNoteListItemDto(
                n.Id,
                n.Number,
                n.NoteDate,
                n.SalesInvoice != null ? n.SalesInvoice.Number : null,
                n.Customer != null ? n.Customer.Name : null,
                n.Total,
                n.TaxAmount,
                n.Status,
                n.SettlementState))
            .FirstOrDefaultAsync(ct);

        return item is null
            ? Result<SalesDebitNoteListItemDto>.Failure("إشعار المدين غير موجود.")
            : Result<SalesDebitNoteListItemDto>.Success(item);
    }
}

/// <summary>يقرأ إشعاراً واحداً ببياناته الأساسية — يحتاجه مسار الطباعة الذي يحمل معرّف الإشعار.</summary>
public sealed record GetSalesCreditNoteQuery(Guid CreditNoteId) : IRequest<Result<SalesCreditNoteListItemDto>>;

public sealed class GetSalesCreditNoteQueryHandler(IRepository<SalesCreditNote> notes)
    : IRequestHandler<GetSalesCreditNoteQuery, Result<SalesCreditNoteListItemDto>>
{
    public async Task<Result<SalesCreditNoteListItemDto>> Handle(GetSalesCreditNoteQuery request, CancellationToken ct)
    {
        var item = await notes.Query()
            .AsNoTracking()
            .Where(n => n.Id == request.CreditNoteId && !n.IsDeleted)
            .Select(n => new SalesCreditNoteListItemDto(
                n.Id,
                n.Number,
                n.NoteDate,
                n.SalesInvoice != null ? n.SalesInvoice.Number : null,
                n.Customer != null ? n.Customer.Name : null,
                n.Total,
                n.TaxAmount,
                n.Status,
                n.SettlementState))
            .FirstOrDefaultAsync(ct);

        return item is null
            ? Result<SalesCreditNoteListItemDto>.Failure("إشعار الدائن غير موجود.")
            : Result<SalesCreditNoteListItemDto>.Success(item);
    }
}

public sealed record GetInvoiceForDebitNoteQuery(Guid InvoiceId)    : IRequest<Result<InvoiceForDebitNoteDto>>;

public sealed class GetInvoiceForDebitNoteQueryHandler(IRepository<SalesInvoice> invoices)
    : IRequestHandler<GetInvoiceForDebitNoteQuery, Result<InvoiceForDebitNoteDto>>
{
    public async Task<Result<InvoiceForDebitNoteDto>> Handle(GetInvoiceForDebitNoteQuery request, CancellationToken ct)
    {
        var invoice = await invoices.Query()
            .AsNoTracking()
            .Include(i => i.Customer)
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId && !i.IsDeleted, ct);

        if (invoice is null)
        {
            return Result<InvoiceForDebitNoteDto>.Failure("الفاتورة غير موجودة.");
        }

        return Result<InvoiceForDebitNoteDto>.Success(new InvoiceForDebitNoteDto(
            invoice.Id,
            invoice.Number,
            invoice.InvoiceDate,
            invoice.Customer?.Name,
            invoice.Total,
            invoice.PaidAmount,
            invoice.ReturnedAmount,
            invoice.CreditNoteAmount,
            invoice.DebitNoteAmount,
            invoice.RemainingAmount));
    }
}

public sealed record GetInvoiceForCreditNoteQuery(Guid InvoiceId)
    : IRequest<Result<InvoiceForCreditNoteDto>>;

public sealed class GetInvoiceForCreditNoteQueryHandler(
    IRepository<SalesInvoice> invoices,
    IRepository<SalesCreditNote> creditNotes,
    IRepository<SalesCreditNoteItem> creditNoteItems)
    : IRequestHandler<GetInvoiceForCreditNoteQuery, Result<InvoiceForCreditNoteDto>>
{
    public async Task<Result<InvoiceForCreditNoteDto>> Handle(GetInvoiceForCreditNoteQuery request, CancellationToken ct)
    {
        var invoice = await invoices.Query()
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Items).ThenInclude(it => it.Item)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId && !i.IsDeleted, ct);

        if (invoice is null)
        {
            return Result<InvoiceForCreditNoteDto>.Failure("الفاتورة غير موجودة.");
        }

        var previouslyCredited = await (
                from ci in creditNoteItems.Query()
                join cn in creditNotes.Query() on ci.SalesCreditNoteId equals cn.Id
                where cn.SalesInvoiceId == invoice.Id && cn.Status == NoteStatus.Posted
                group ci by ci.SalesInvoiceItemId into g
                select new { SalesInvoiceItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);

        var creditedLookup = previouslyCredited.ToDictionary(p => p.SalesInvoiceItemId ?? Guid.Empty, p => p.Quantity);

        var items = invoice.Items.Select(x =>
        {
            var already = creditedLookup.GetValueOrDefault(x.Id, 0m);
            return new InvoiceItemForCreditNoteDto(
                x.Id,
                x.ItemId,
                x.Item?.Name,
                x.ItemUnit?.UnitOfMeasure?.Name,
                x.Quantity,
                Math.Max(0m, x.Quantity - already),
                x.FinalPrice,
                x.LineTotal);
        }).ToList();

        return Result<InvoiceForCreditNoteDto>.Success(new InvoiceForCreditNoteDto(
            invoice.Id,
            invoice.Number,
            invoice.InvoiceDate,
            invoice.Customer?.Name,
            invoice.Total,
            invoice.PaidAmount,
            invoice.ReturnedAmount,
            invoice.DebitNoteAmount,
            invoice.CreditNoteAmount,
            invoice.RemainingAmount,
            items));
    }
}