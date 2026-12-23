using System.Text.RegularExpressions;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

public sealed record BarcodeRequest(string Barcode, bool IsPrimary, Guid? ItemUnitId = null, string? Description = null, Guid? Id = null);

public sealed record ItemUnitRequest(
    Guid UnitOfMeasureId,
    decimal ConversionFactor,
    decimal PurchaseCost,
    decimal DefaultSellingPrice,
    decimal? FinalSellingPrice = null);

public sealed record ItemStockRequest(Guid WarehouseId, decimal OpeningQuantity = 0, decimal DangerQuantity = 0);

public sealed record CreateItemCommand(
    string Code,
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
    List<ItemUnitRequest> Units,
    List<BarcodeRequest> Barcodes,
    List<ItemStockRequest> InitialStocks,
    bool IsWeighed = false,
    string? WeightCode = null)
    : IRequest<Result<ItemDto>>;

public sealed class CreateItemCommandValidator : AbstractValidator<CreateItemCommand>
{
    public CreateItemCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود الصنف مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم الصنف مطلوب.");
        RuleFor(x => x.PurchaseUnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultSellingPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Units).NotEmpty().WithMessage("يجب إضافة وحدة قياس واحدة على الأقل (الأساسية بمعامل 1).");
        RuleFor(x => x.Units)
            .Must(x => x.Count == 0 || x[0].ConversionFactor == 1)
            .WithMessage("أول وحدة يجب أن تكون الوحدة الأساسية بمعامل تحويل = 1.");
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

public sealed class CreateItemCommandHandler(
    IRepository<Item> items,
    IRepository<ItemBarcode> barcodes,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateItemCommand, Result<ItemDto>>
{
    public async Task<Result<ItemDto>> Handle(CreateItemCommand request, CancellationToken ct)
    {
        var codeExists = await items.Query()
            .AnyAsync(i => i.Code == request.Code.Trim() && !i.IsDeleted, ct);

        if (codeExists)
        {
            return Result<ItemDto>.Failure("كود الصنف مسجّل مسبقاً.");
        }

        // Cross-item barcode uniqueness. The DB unique index enforces this too,
        // but a friendly error beats a raw SqlException being surfaced to the user.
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
                .Where(b => !b.Item.IsDeleted && barcodeCodes.Contains(b.Barcode))
                .Select(b => b.Barcode)
                .FirstOrDefaultAsync(ct);

            if (conflict is not null)
            {
                return Result<ItemDto>.Failure($"الباركود «{conflict}» مسجّل مسبقاً لصنف آخر.");
            }
        }

        string? weightCode = null;
        if (request.IsWeighed)
        {
            weightCode = ComputeWeightCode(request.WeightCode, request.Code);
            var taken = await items.Query()
                .AnyAsync(i => i.WeightCode == weightCode && !i.IsDeleted, ct);

            if (taken)
            {
                return Result<ItemDto>.Failure($"كود الوزن «{weightCode}» مستخدم لصنف آخر؛ اختر كودًا مختلفًا.");
            }
        }

        var item = Item.Create(
            request.Code,
            request.Name,
            request.PurchaseUnitCost,
            request.DefaultSellingPrice,
            request.FinalSellingPrice,
            request.MainCategoryId,
            request.SubCategoryId,
            request.BrandId,
            request.DefaultSupplierId,
            request.ProductionDate,
            request.ExpiryDate,
            request.Notes,
            request.IsWeighed,
            weightCode);

        foreach (var unit in request.Units)
        {
            item.AddUnit(unit.UnitOfMeasureId, unit.ConversionFactor, unit.PurchaseCost, unit.DefaultSellingPrice, unit.FinalSellingPrice);
        }

        // شاشة الإنشاء ترسل في «الوحدة (اختياري)» معرّف وحدة القياس وليس معرّف سجل
        // وحدة الصنف — سجلات الوحدات تُنشأ في نفس الحفظ ومعرّفاتها غير مجهولة للواجهة
        // مسبقاً. نربط الباركود بسجلّ الوحدة المناسب، وإلا ضرب القيد الأجنبي
        // FK_ItemBarcodes_ItemUnits_ItemUnitId عند الإدراج.
        var unitByMeasure = item.Units.ToDictionary(u => u.UnitOfMeasureId, u => u.Id);
        foreach (var barcode in request.Barcodes)
        {
            Guid? itemUnitId = null;
            if (barcode.ItemUnitId is { } unitOfMeasureId)
            {
                if (!unitByMeasure.TryGetValue(unitOfMeasureId, out var resolvedUnitId))
                {
                    return Result<ItemDto>.Failure("وحدة هذا الباركود غير مطابقة لإحدى وحدات الصنف المضافة.");
                }

                itemUnitId = resolvedUnitId;
            }

            item.AddBarcode(barcode.Barcode, barcode.IsPrimary, itemUnitId, barcode.Description);
        }

        // Single-primary + SKU fallback: with no primary barcode the domain promotes
        // the first, and with no barcode at all the item's own code (SKU) becomes
        // the primary barcode — the contract the scanner needs to sell the item.
        // كود الصنف بيرجع باركود أساسي افتراضي، والفهرس الفريد على الباركود عالمي:
        // لو صنف تاني حاجز نفس القيمة، الحفظ بيرمي duplicate key بدل رسالة مفهومة
        // بتقول لمحمد يصلّح أنهي صنف.
        if (item.Barcodes.Count == 0)
        {
            var sku = item.Code.Trim();
            var skuOwner = await barcodes.Query()
                .Where(b => b.Barcode == sku)
                .Select(b => new { b.Item.Code, b.Item.Name })
                .FirstOrDefaultAsync(ct);

            if (skuOwner is not null)
            {
                return Result<ItemDto>.Failure(
                    $"كود الصنف «{request.Code}» مستخدم كباركود للصنف «{skuOwner.Name}» (كود {skuOwner.Code}) — فيه صنفين بنفس الكود؛ غيّر كود واحد منهم أو أضف باركودًا خاصًا بالصنف.");
            }
        }

        item.EnsurePrimaryBarcodeOrDefault(item.Code);

        foreach (var stock in request.InitialStocks)
        {
            item.AddStock(stock.WarehouseId, stock.OpeningQuantity, stock.DangerQuantity);

            // الرصيد الافتتاحي جزء من المخزون، فمتوسط التكلفة بيبدأ بتكلفة الشراء
            // بدل ما يفضل صفر لحد أول فاتورة شراء.
            item.SeedAverageCostFromOpeningStock(stock.OpeningQuantity);
        }

        items.Add(item);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            return Result<ItemDto>.Failure(TranslateSaveError(ex));
        }

        return Result<ItemDto>.Success(ItemMapper.ToDto(item));
    }

    /// <summary>
    /// شبكة أمان: أي تعارض قاعدة بيانات متبقٍ (سباق كود/باركود مكرر، قيمة مفتاح
    /// أجنبي غير موجودة، انقطاع بيانات) يصدر للمستخدم كرسالة عربية مفهومة بدل
    /// رسالة EF الإنجليزية العامة، مع إبقاء نص الخطأ الداخلي للرجوع إليه.
    /// </summary>
    internal static string TranslateSaveError(DbUpdateException ex)
    {
        var inner = ex.InnerException;
        while (inner is not null && inner.InnerException is not null)
        {
            inner = inner.InnerException;
        }

        var message = inner?.Message ?? ex.Message;

        if (message.Contains("FK_", StringComparison.OrdinalIgnoreCase))
        {
            return "تعذّر الحفظ: قيمة مُحالة غير موجودة (راجع التصنيف/المورد/الوحدة/المخزن المختار).";
        }

        if (message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
            || message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
        {
            return DescribeDuplicate(message);
        }

        if (message.Contains("truncat", StringComparison.OrdinalIgnoreCase))
        {
            return "تعذّر الحفظ: قيمة أطول من الحد المسموح لأحد الحقول.";
        }

        return $"تعذّر الحفظ: {message}";
    }

    private static readonly Regex DuplicateIndexPattern =
        new(@"unique index '([^']+)'", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex DuplicateValuePattern =
        new(@"duplicate key value is \(([^)]*)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// يترجم خطأ تكرار المفتاح لرسالة تقول أنهي حقل وأنهي قيمة اتكررت، بدل الرسالة
    /// العامة «الكود أو الباركود» اللي مش بتوريك السبب ولا أنهي حقل بالظبط.
    /// </summary>
    internal static string DescribeDuplicate(string sqlMessage)
    {
        var indexMatch = DuplicateIndexPattern.Match(sqlMessage);
        var valueMatch = DuplicateValuePattern.Match(sqlMessage);

        var index = indexMatch.Success ? indexMatch.Groups[1].Value : string.Empty;
        var value = valueMatch.Success ? valueMatch.Groups[1].Value.Trim() : null;
        var quotedValue = string.IsNullOrWhiteSpace(value) ? string.Empty : $" «{value}»";

        if (index.Contains("ItemBarcodes_Barcode", StringComparison.OrdinalIgnoreCase))
        {
            return $"تعذّر الحفظ: الباركود{quotedValue} مسجّل مسبقاً لصنف آخر.";
        }

        if (index.Contains("ItemBarcodes_ItemId_IsPrimary", StringComparison.OrdinalIgnoreCase))
        {
            return "تعذّر الحفظ: الصنف له أكتر من باركود أساسي — خلّي باركود واحد بس أساسي.";
        }

        if (index.Contains("WeightCode", StringComparison.OrdinalIgnoreCase))
        {
            return $"تعذّر الحفظ: كود الوزن{quotedValue} مستخدم لصنف آخر.";
        }

        if (index.Contains("Code", StringComparison.OrdinalIgnoreCase))
        {
            return $"تعذّر الحفظ: كود الصنف{quotedValue} مسجّل مسبقاً لصنف آخر.";
        }

        // أي قيد تاني: بنذكر اسمه في آخر الرسالة عشان يبان على طول أنهي فهرس بيرفض.
        var suffix = indexMatch.Success ? $" (القيد: {index})" : string.Empty;

        return string.IsNullOrWhiteSpace(value)
            ? $"تعذّر الحفظ: سجل مكرر — القيمة مسجّلة مسبقاً في حقل فريد{suffix}."
            : $"تعذّر الحفظ: القيمة{quotedValue} مسجّلة مسبقاً في حقل فريد{suffix}.";
    }

    /// <summary>
    /// يحدد كود الوزن: يستخدم الكود المُمرَّر، أو يستنتجه من كود الصنف الرقمي،
    /// أو يولّد كودًا عشوائيًا (5 أرقام) عند تعذّر الاستنتاج.
    /// </summary>
    internal static string ComputeWeightCode(string? requestedCode, string itemCode)
    {
        if (!string.IsNullOrWhiteSpace(requestedCode))
        {
            return WeighingBarcode.NormalizeItemCode(requestedCode);
        }

        return itemCode.Trim().All(char.IsAsciiDigit)
            ? WeighingBarcode.NormalizeItemCode(itemCode)
            : Random.Shared.Next(1, 100000).ToString("D5");
    }
}

