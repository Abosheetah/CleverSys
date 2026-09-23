using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record ListStockTransfersQuery(int Take = 50) : IRequest<Result<List<StockTransferListItemDto>>>;

public sealed class ListStockTransfersQueryValidator : AbstractValidator<ListStockTransfersQuery>
{
    public ListStockTransfersQueryValidator()
    {
        RuleFor(x => x.Take).InclusiveBetween(1, 200);
    }
}

public sealed class ListStockTransfersQueryHandler(IRepository<StockTransfer> transfers)
    : IRequestHandler<ListStockTransfersQuery, Result<List<StockTransferListItemDto>>>
{
    public async Task<Result<List<StockTransferListItemDto>>> Handle(ListStockTransfersQuery request, CancellationToken ct)
    {
        var rows = await transfers.Query()
            .Where(t => !t.IsDeleted)
            .OrderByDescending(t => t.TransferDate)
            .ThenByDescending(t => t.CreatedAt)
            .Take(request.Take)
            .Select(t => new StockTransferListItemDto(
                t.Id,
                t.Number,
                t.TransferDate,
                t.FromWarehouse!.Name,
                t.ToWarehouse!.Name,
                t.Status,
                null,
                t.Items.Count,
                t.Notes,
                t.CreatedBy))
            .ToListAsync(ct);

        rows = rows
            .Select(r => r with { StatusName = StockTransferStatusNames.Name(r.Status) })
            .ToList();

        return Result<List<StockTransferListItemDto>>.Success(rows);
    }
}