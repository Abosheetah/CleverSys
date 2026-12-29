using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

/// <summary>
/// تحديد سعر الجملة لوحدة صنف. null معناه إن الجملة بترجع لسعر التجزئة.
/// </summary>
public sealed record SetItemUnitWholesalePriceCommand(Guid ItemUnitId, decimal? WholesalePrice)
    : IRequest<Result<decimal?>>;

public sealed class SetItemUnitWholesalePriceCommandValidator
    : AbstractValidator<SetItemUnitWholesalePriceCommand>
{
    public SetItemUnitWholesalePriceCommandValidator()
    {
        RuleFor(x => x.ItemUnitId).NotEmpty().WithMessage("وحدة الصنف مطلوبة.");
        RuleFor(x => x.WholesalePrice).GreaterThanOrEqualTo(0)
            .When(x => x.WholesalePrice.HasValue)
            .WithMessage("سعر الجملة لا يمكن أن يكون سالباً.");
    }
}

public sealed class SetItemUnitWholesalePriceCommandHandler(
    IRepository<ItemUnit> units,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetItemUnitWholesalePriceCommand, Result<decimal?>>
{
    public async Task<Result<decimal?>> Handle(
        SetItemUnitWholesalePriceCommand request,
        CancellationToken ct)
    {
        var unit = await units.Query().FirstOrDefaultAsync(u => u.Id == request.ItemUnitId && !u.IsDeleted, ct);
        if (unit is null)
        {
            return Result<decimal?>.Failure("وحدة الصنف غير موجودة.");
        }

        unit.SetWholesalePrice(request.WholesalePrice is null ? null : decimal.Round(request.WholesalePrice.Value, 2));
        await unitOfWork.SaveChangesAsync(ct);

        return Result<decimal?>.Success(unit.WholesalePrice);
    }
}

/// <summary>سعرين الوحدة: تجزئة وجملة — لشاشة البيع والصنف.</summary>
public sealed record ItemUnitPricesDto(Guid ItemUnitId, decimal RetailPrice, decimal? WholesalePrice);

public sealed record GetItemUnitPricesQuery(Guid ItemUnitId) : IRequest<Result<ItemUnitPricesDto>>;

public sealed class GetItemUnitPricesQueryHandler(IRepository<ItemUnit> units)
    : IRequestHandler<GetItemUnitPricesQuery, Result<ItemUnitPricesDto>>
{
    public async Task<Result<ItemUnitPricesDto>> Handle(GetItemUnitPricesQuery request, CancellationToken ct)
    {
        var unit = await units.Query().AsNoTracking()
            .Where(u => u.Id == request.ItemUnitId && !u.IsDeleted)
            .Select(u => new { u.Id, u.DefaultSellingPrice, u.FinalSellingPrice, u.WholesalePrice })
            .FirstOrDefaultAsync(ct);

        if (unit is null)
        {
            return Result<ItemUnitPricesDto>.Failure("وحدة الصنف غير موجودة.");
        }

        return Result<ItemUnitPricesDto>.Success(new ItemUnitPricesDto(
            unit.Id,
            unit.FinalSellingPrice ?? unit.DefaultSellingPrice,
            unit.WholesalePrice));
    }
}
