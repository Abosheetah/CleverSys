using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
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
        RuleForEach(x => x.Units).ChildRules(u =>
        {
            u.RuleFor(x => x.ConversionFactor).GreaterThan(0).WithMessage("معامل تحويل الوحدة يجب أن يكون أكبر من صفر.");
            u.RuleFor(x => x.PurchaseCost).GreaterThanOrEqualTo(0).WithMessage("تكلفة الشراء لا يمكن أن تكون سالبة.");
            u.RuleFor(x => x.DefaultSellingPrice).GreaterThanOrEqualTo(0).WithMessage("سعر البيع لا يمكن أن يكون سالبًا.");
        });
        RuleForEach(x => x.Barcodes).ChildRules(b =>
        {
            b.RuleFor(x => x.Barcode).NotEmpty().WithMessage("قيمة الباركود مطلوبة.");
        });
        RuleFor(x => x.ExpiryDate)
            .GreaterThanOrEqualTo(x => x.ProductionDate)
            .When(x => x.ProductionDate.HasValue && x.ExpiryDate.HasValue)
            .WithMessage("تاريخ الانتهاء لا يمكن أن يسبق تاريخ الإنتاج.");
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
    IRepository<ItemUnit> units,
    IRepository<ItemBarcode> barcodes,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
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
        // are matched and updated in place below. The DB unique index backs this up.
        var barcodeCodes = request.Barcodes
            .Select(b => b.Barcode?.Trim())
            .Where(b => !string.IsNullOrEmpty(b))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (barcodeCodes.Count != request.Barcodes.Count(b => !string.IsNullOrWhiteSpace(b.Barcode)))
        {
            return Result<ItemDto>.Failure("الباركود مكرر داخل الطلب نفسه.");
        }

        // الفهرس الفريد على الباركود عالمي (مش مربوط بالصنف) ولا يستثني باركودات
        // الأصناف المحذوفة، فالفحص لازم يطابق الفهرس بالظبط: أي صف في الجدول بيحجز
        // القيمة. الاستثناء الوحيد صفوف الصنف اللي بيتعدّل ده.
        // الرسالة بتقول الصنف التاني بالاسم والكود عشان محمد يلاقيه من الواجهة.
        if (barcodeCodes.Count > 0)
        {
            var conflict = await barcodes.Query()
                .Where(b => b.ItemId != item.Id && barcodeCodes.Contains(b.Barcode))
                .Select(b => new { b.Barcode, OwnerCode = b.Item.Code, OwnerName = b.Item.Name })
                .FirstOrDefaultAsync(ct);

            if (conflict is not null)
            {
                return Result<ItemDto>.Failure(
                    $"الباركود «{conflict.Barcode}» مسجّل للصنف «{conflict.OwnerName}» (كود {conflict.OwnerCode}) — استخدم باركودًا مختلفًا.");
            }
        }

        // صلاحية مستقلة: الكاشير يعدّل بيانات الصنف، لكنه ميقدرش يوقفه أو يفعّله.
        if (request.IsActive != item.IsActive && !currentUser.HasPermission(SystemPermission.DeactivateItems))
        {
            return Result<ItemDto>.Failure("إيقاف أو تفعيل الصنف متاح للمدير فقط.");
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

        // الوحدات والباركودات تُعدَّل في مكانها: فواتير المبيعات والمشتريات تُشير
        // إلى معرّف سجل وحدة الصنف (ItemUnit) بقيد أجنبي يمنع الحذف. لم نعد نمسح
        // المجموعات ونعيد إنشاءها، بل نطابق طلب التعديل على الصفوف الموجودة.
        var existingUnits = item.Units.ToDictionary(u => u.UnitOfMeasureId);
        var existingUnitIds = item.Units.Select(u => u.Id).ToHashSet();

        foreach (var unit in request.Units)
        {
            if (existingUnits.TryGetValue(unit.UnitOfMeasureId, out var existing))
            {
                existing.Update(unit.ConversionFactor, unit.PurchaseCost, unit.DefaultSellingPrice, unit.FinalSellingPrice);
                continue;
            }

            var added = item.AddUnit(unit.UnitOfMeasureId, unit.ConversionFactor, unit.PurchaseCost, unit.DefaultSellingPrice, unit.FinalSellingPrice);
            existingUnits[unit.UnitOfMeasureId] = added;
        }

        var existingBarcodes = item.Barcodes.ToList();
        var existingBarcodeIds = existingBarcodes.Select(b => b.Id).ToHashSet();
        var barcodeById = existingBarcodes.ToDictionary(b => b.Id);
        var barcodeByValue = existingBarcodes
            .GroupBy(b => b.Barcode.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var usedBarcodeIds = new HashSet<Guid>();

        // الأساسي مش بيتحدد جوه الحلقة: تعيينه أثناء المرور على الصفوف كان ممكن
        // يسيب صفّين أساسيين في نفس الحفظ، والفهرس الفريد بيرفض ده برسالة «سجل مكرر».
        Guid? requestedPrimaryId = null;

        foreach (var barcode in request.Barcodes)
        {
            ItemBarcode? target = null;
            if (barcode.Id is { } barcodeId)
            {
                barcodeById.TryGetValue(barcodeId, out target);
            }

            target ??= barcodeByValue.TryGetValue(barcode.Barcode.Trim(), out var byValue) ? byValue : null;

            // حقل «الوحدة» في الباركود يحمل معرّف وحدة القياس (UnitOfMeasure)
            // من شاشة التعديل، بينما القيد الأجنبي يشير إلى سجل وحدة الصنف.
            Guid? itemUnitId = null;
            if (barcode.ItemUnitId is { } unitOfMeasureId)
            {
                if (!existingUnits.TryGetValue(unitOfMeasureId, out var unit))
                {
                    return Result<ItemDto>.Failure("وحدة هذا الباركود غير مطابقة لإحدى وحدات الصنف المضافة.");
                }

                itemUnitId = unit.Id;
            }

            if (target is not null && usedBarcodeIds.Add(target.Id))
            {
                target.ChangeBarcode(barcode.Barcode);
                target.UpdateVariantDescription(barcode.Description);
                target.SetUnit(itemUnitId);

                if (barcode.IsPrimary && requestedPrimaryId is null)
                {
                    requestedPrimaryId = target.Id;
                }
            }
            else
            {
                var addedBarcode = item.AddBarcode(barcode.Barcode, isPrimary: false, itemUnitId, barcode.Description);

                if (barcode.IsPrimary && requestedPrimaryId is null)
                {
                    requestedPrimaryId = addedBarcode.Id;
                }
            }
        }

        // تُحذف فقط الصفوف غير المطلوبة؛ إبقاؤها يسبب تعارض الفهرس الفريد عندما
        // تُعاد قيمة باركود محذوفة للاستخدام في نفس الحفظ.
        foreach (var stale in existingBarcodes.Where(b => !usedBarcodeIds.Contains(b.Id)))
        {
            item.Barcodes.Remove(stale);
        }

        // الأساسي يتطبّق مرة واحدة بعد ما الصفوف كلها اتظبطت، فيفضل أساسي واحد بالظبط.
        if (requestedPrimaryId is { } primaryId && item.Barcodes.Any(b => b.Id == primaryId))
        {
            item.SetPrimaryBarcode(primaryId);
        }

        // ضمان باركود أساسي واحد؛ ولو الصنف مالوش باركودات خالص بيرجع لكود الصنف.
        // الفهرس الفريد على الباركود عالمي، فكود الصنف نفسه ممكن يكون محجوز كباركود
        // لصنف تاني (أشهر سبب: صنفين بنفس الكود) — ووقتها الحفظ كان بيرمي duplicate
        // key برسالة «سجل مكرر» مش مفهومة ومش بتقول لمحمد يصلّح إيه.
        if (item.Barcodes.Count == 0)
        {
            var sku = item.Code.Trim();
            var skuOwner = await barcodes.Query()
                .Where(b => b.ItemId != item.Id && b.Barcode == sku)
                .Select(b => new { b.Item.Code, b.Item.Name })
                .FirstOrDefaultAsync(ct);

            if (skuOwner is not null)
            {
                return Result<ItemDto>.Failure(
                    $"كود الصنف «{item.Code}» مستخدم كباركود للصنف «{skuOwner.Name}» (كود {skuOwner.Code}) — يعني فيه صنفين بنفس الكود؛ غيّر كود واحد منهم أو أضف باركودًا خاصًا بالصنف.");
            }
        }

        item.EnsurePrimaryBarcodeOrDefault(item.Code);

        // الصفوف الجديدة تُكتشف عبر مجموعة الصنف المُتتبَّعة، ومفاتيحها تُولَّد داخل
        // الكيان بقيم غير افتراضية؛ لذلك يعتبرها EF صفوفاً موجودة ويُصدر UPDATE
        // لصف غير موجود. تسجيلها صراحةً في المستودع يجعلها INSERT.
        foreach (var created in item.Units.Where(u => !existingUnitIds.Contains(u.Id)))
        {
            units.Add(created);
        }

        foreach (var created in item.Barcodes.Where(b => !existingBarcodeIds.Contains(b.Id)))
        {
            barcodes.Add(created);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            return Result<ItemDto>.Failure(CreateItemCommandHandler.TranslateSaveError(ex));
        }

        return Result<ItemDto>.Success(ItemMapper.ToDto(item));
    }
}

