using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

public sealed record UpdateItemCommand(
    Guid Id,
    string Name,
    Guid? MainCategoryId,
    Guid? SubCategoryId,
    Guid? BrandId,
    Guid? DefaultSupplierId,
    decimal PurchaseUnitCost,
    decimal DefaultSellingPrice,
    decimal? FinalSellingPrice,
    DateOnly? ProductionDate,
    DateOnly? ExpiryDate,
    string? Notes,
    bool IsActive,
    List<ItemUnitRequest> Units,
    List<BarcodeRequest> Barcodes,
    bool IsWeighed = false,
    string? WeightCode = null)
    : IRequest<Result<ItemDto>>;

public sealed class UpdateItemCommandValidator : AbstractValidator<UpdateItemCommand>
{
    public UpdateItemCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم الصنف مطلوب.");
        RuleFor(x => x.PurchaseUnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultSellingPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Units).NotEmpty().WithMessage("يجب إضافة وحدة قياس واحدة على الأقل.");
        RuleFor(x => x.Units)
            .Must(x => x.Count == 0 || x[0].ConversionFactor == 1)
            .WithMessage("أول وحدة يجب أن تكون الوحدة الأساسية بمعامل تحويل = 1.");
        When(x => x.IsWeighed, () =>
        {
            RuleFor(x => x.WeightCode)
                .Must(code => string.IsNullOrWhiteSpace(code) || code.All(char.IsAsciiDigit))
                .WithMessage("كود الوزن يجب أن يكون أرقامًا فقط.");
        });
    }
}

public sealed class UpdateItemCommandHandler(
    IRepository<Item> items,
    IRepository<ItemBarcode> barcodes,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateItemCommand, Result<ItemDto>>
{
    public async Task<Result<ItemDto>> Handle(UpdateItemCommand request, CancellationToken ct)
    {
        var item = await items.Query()
            .Include(i => i.Barcodes)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .Include(i => i.Stocks).ThenInclude(s => s.Warehouse)
            .FirstOrDefaultAsync(i => i.Id == request.Id, ct);

        if (item is null)
        {
            return Result<ItemDto>.Failure("الصنف غير موجود.");
        }

        // Cross-item barcode uniqueness — excluding this item's own barcodes, which
        // are cleared and re-created below. The DB unique index backs this up.
        var barcodeCodes = request.Barcodes
            .Select(b => b.Barcode?.Trim())
            .Where(b => !string.IsNullOrEmpty(b))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (barcodeCodes.Count != request.Barcodes.Count(b => !string.IsNullOrWhiteSpace(b.Barcode)))
        {
            return Result<ItemDto>.Failure("الباركود مكرر داخل الطلب نفسه.");
        }

        if (barcodeCodes.Count > 0)
        {
            var conflict = await barcodes.Query()
                .Where(b => b.ItemId != item.Id && !b.Item.IsDeleted && barcodeCodes.Contains(b.Barcode))
                .Select(b => b.Barcode)
                .FirstOrDefaultAsync(ct);

            if (conflict is not null)
            {
                return Result<ItemDto>.Failure($"الباركود «{conflict}» مسجّل مسبقاً لصنف آخر.");
            }
        }

        item.UpdateBasicInfo(request.Name, request.MainCategoryId, request.SubCategoryId, request.BrandId, request.DefaultSupplierId, request.Notes);
        item.SetDates(request.ProductionDate, request.ExpiryDate);
        item.SetPrices(request.PurchaseUnitCost, request.DefaultSellingPrice, request.FinalSellingPrice);
        item.SetActive(request.IsActive);

        string? weightCode = null;
        if (request.IsWeighed)
        {
            weightCode = CreateItemCommandHandler.ComputeWeightCode(request.WeightCode, item.Code);
            var taken = await items.Query()
                .AnyAsync(i => i.WeightCode == weightCode && i.Id != item.Id && !i.IsDeleted, ct);

            if (taken)
            {
                return Result<ItemDto>.Failure($"كود الوزن «{weightCode}» مستخدم لصنف آخر؛ اختر كودًا مختلفًا.");
            }
        }

        item.SetWeighing(request.IsWeighed, weightCode);

        item.Barcodes.Clear();
        item.Units.Clear();

        foreach (var unit in request.Units)
        {
            item.AddUnit(unit.UnitOfMeasureId, unit.ConversionFactor, unit.PurchaseCost, unit.DefaultSellingPrice, unit.FinalSellingPrice);
        }

        foreach (var barcode in request.Barcodes)
        {
            item.AddBarcode(barcode.Barcode, barcode.IsPrimary, barcode.ItemUnitId, barcode.Description);
        }

        // Guarantee exactly one primary barcode; fall back to the SKU when cleared.
        item.EnsurePrimaryBarcodeOrDefault(item.Code);

        await unitOfWork.SaveChangesAsync(ct);

        return Result<ItemDto>.Success(ItemMapper.ToDto(item));
    }
}