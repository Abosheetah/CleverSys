using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

/// <summary>سطر في سجل تغييرات الأسعار.</summary>
public sealed record ItemPriceChangeDto(
    Guid Id,
    decimal OldPrice,
    decimal NewPrice,
    decimal Difference,
    string? ChangedByUsername,
    DateTime ChangedAt,
    string? Reason);

/// <summary>تغيير سعر البيع من الموبايل — بلا سقف، وكل تغيير بيتسجل في سجل الأسعار.</summary>
public sealed record ChangeItemSellingPriceCommand(Guid ItemId, decimal NewPrice, string? Reason = null)
    : IRequest<Result<ItemPriceChangeDto>>;

public sealed class ChangeItemSellingPriceCommandValidator : AbstractValidator<ChangeItemSellingPriceCommand>
{
    public ChangeItemSellingPriceCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty().WithMessage("الصنف مطلوب.");
        RuleFor(x => x.NewPrice).GreaterThanOrEqualTo(0).WithMessage("السعر لا يمكن أن يكون سالباً.");
        RuleFor(x => x.Reason).MaximumLength(300);
    }
}

public sealed class ChangeItemSellingPriceCommandHandler(
    IRepository<Item> items,
    IRepository<ItemPriceChangeLog> logs,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<ChangeItemSellingPriceCommand, Result<ItemPriceChangeDto>>
{
    public async Task<Result<ItemPriceChangeDto>> Handle(
        ChangeItemSellingPriceCommand request,
        CancellationToken ct)
    {
        var item = await items.Query().FirstOrDefaultAsync(i => i.Id == request.ItemId && !i.IsDeleted, ct);
        if (item is null)
        {
            return Result<ItemPriceChangeDto>.Failure("الصنف غير موجود.");
        }

        var newPrice = decimal.Round(request.NewPrice, 2);
        var oldPrice = item.FinalSellingPrice ?? item.DefaultSellingPrice;

        if (oldPrice == newPrice)
        {
            return Result<ItemPriceChangeDto>.Failure("السعر الجديد زي السعر الحالي — مفيش تغيير يتسجل.");
        }

        item.SetPrices(item.PurchaseUnitCost, newPrice, item.FinalSellingPrice is null ? null : newPrice);

        var log = ItemPriceChangeLog.Create(
            item.Id,
            oldPrice,
            newPrice,
            currentUser.Username,
            currentUser.UserId,
            DateTime.Now,
            request.Reason);

        logs.Add(log);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<ItemPriceChangeDto>.Success(new ItemPriceChangeDto(
            log.Id,
            log.OldPrice,
            log.NewPrice,
            log.Difference,
            log.ChangedByUsername,
            log.ChangedAt,
            log.Reason));
    }
}

/// <summary>سجل تغييرات أسعار صنف — الأحدث الأول.</summary>
public sealed record ListItemPriceChangesQuery(Guid ItemId, int Limit = 50)
    : IRequest<Result<IReadOnlyList<ItemPriceChangeDto>>>;

public sealed class ListItemPriceChangesQueryHandler(IRepository<ItemPriceChangeLog> logs)
    : IRequestHandler<ListItemPriceChangesQuery, Result<IReadOnlyList<ItemPriceChangeDto>>>
{
    public async Task<Result<IReadOnlyList<ItemPriceChangeDto>>> Handle(
        ListItemPriceChangesQuery request,
        CancellationToken ct)
    {
        var limit = request.Limit is <= 0 or > 200 ? 50 : request.Limit;

        var rows = await logs.Query()
            .AsNoTracking()
            .Where(l => !l.IsDeleted && l.ItemId == request.ItemId)
            .OrderByDescending(l => l.ChangedAt)
            .Take(limit)
            .Select(l => new ItemPriceChangeDto(
                l.Id,
                l.OldPrice,
                l.NewPrice,
                l.NewPrice - l.OldPrice,
                l.ChangedByUsername,
                l.ChangedAt,
                l.Reason))
            .ToListAsync(ct);

        return Result<IReadOnlyList<ItemPriceChangeDto>>.Success(rows);
    }
}

/// <summary>إيقاف/تفعيل صنف من الموبايل.</summary>
public sealed record SetItemActiveCommand(Guid ItemId, bool IsActive) : IRequest<Result<bool>>;

public sealed class SetItemActiveCommandHandler(
    IRepository<Item> items,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetItemActiveCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(SetItemActiveCommand request, CancellationToken ct)
    {
        var item = await items.Query().FirstOrDefaultAsync(i => i.Id == request.ItemId && !i.IsDeleted, ct);
        if (item is null)
        {
            return Result<bool>.Failure("الصنف غير موجود.");
        }

        if (item.IsActive == request.IsActive)
        {
            return Result<bool>.Success(item.IsActive);
        }

        item.SetActive(request.IsActive);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<bool>.Success(item.IsActive);
    }
}

/// <summary>حد الخطر (الحد الأدنى) لصنف في مخزن من الموبايل.</summary>
public sealed record SetItemDangerQuantityCommand(Guid ItemId, Guid WarehouseId, decimal DangerQuantity)
    : IRequest<Result<decimal>>;

public sealed class SetItemDangerQuantityCommandValidator : AbstractValidator<SetItemDangerQuantityCommand>
{
    public SetItemDangerQuantityCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty().WithMessage("المخزن مطلوب.");
        RuleFor(x => x.DangerQuantity).GreaterThanOrEqualTo(0).WithMessage("حد الخطر لا يمكن أن يكون سالباً.");
    }
}

public sealed class SetItemDangerQuantityCommandHandler(
    IRepository<ItemWarehouseStock> stocks,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetItemDangerQuantityCommand, Result<decimal>>
{
    public async Task<Result<decimal>> Handle(SetItemDangerQuantityCommand request, CancellationToken ct)
    {
        var stock = await stocks.Query().FirstOrDefaultAsync(
            s => s.ItemId == request.ItemId && s.WarehouseId == request.WarehouseId, ct);

        if (stock is null)
        {
            return Result<decimal>.Failure("الصنف مش موجود في المخزن ده.");
        }

        stock.SetDangerQuantity(decimal.Round(request.DangerQuantity, 3));
        await unitOfWork.SaveChangesAsync(ct);

        return Result<decimal>.Success(stock.DangerQuantity);
    }
}

/// <summary>إضافة باركود لصنف موجود من الموبايل.</summary>
public sealed record AddItemBarcodeCommand(Guid ItemId, string Barcode, string? Description = null)
    : IRequest<Result<Guid>>;

public sealed class AddItemBarcodeCommandValidator : AbstractValidator<AddItemBarcodeCommand>
{
    public AddItemBarcodeCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Barcode).NotEmpty().WithMessage("الباركود مطلوب.");
        RuleFor(x => x.Barcode).MaximumLength(100);
    }
}

public sealed class AddItemBarcodeCommandHandler(
    IRepository<Item> items,
    IRepository<ItemBarcode> barcodes,
    IUnitOfWork unitOfWork)
    : IRequestHandler<AddItemBarcodeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddItemBarcodeCommand request, CancellationToken ct)
    {
        var item = await items.Query().AsNoTracking()
            .Where(i => i.Id == request.ItemId && !i.IsDeleted)
            .Select(i => new { i.Id })
            .FirstOrDefaultAsync(ct);

        if (item is null)
        {
            return Result<Guid>.Failure("الصنف غير موجود.");
        }

        var code = request.Barcode.Trim();
        var exists = await barcodes.Query()
            .AnyAsync(b => !b.IsDeleted && b.Barcode == code, ct);

        if (exists)
        {
            return Result<Guid>.Failure("الباركود ده مستخدم بالفعل على صنف تاني.");
        }

        var barcode = ItemBarcode.Create(request.ItemId, code, isPrimary: false, itemUnitId: null, description: request.Description);
        barcodes.Add(barcode);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<Guid>.Success(barcode.Id);
    }
}
