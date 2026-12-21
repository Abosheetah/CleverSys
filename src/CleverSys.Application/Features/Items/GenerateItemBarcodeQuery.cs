using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.Barcode;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

/// <summary>
/// يطلّع باركود جديد للصنف: EAN-13 في نطاق الاستخدام الداخلي (200–299) برقم تحقق صح،
/// ومش مسجّل لأي صنف تاني في قاعدة البيانات. البادئة دي محجوزة للاستخدام الداخلي،
/// فمستحيل تتلخبط مع باركود مصنع على منتج بيتشرى.
/// </summary>
/// <param name="Exclude">
/// باركودات مكتوبة في نفس الشاشة ولسه ماتحفظتش (صفوف تانية للصنف) — بتُستبعد هي كمان.
/// </param>
public sealed record GenerateItemBarcodeQuery(IReadOnlyList<string>? Exclude = null) : IRequest<Result<string>>;

public sealed class GenerateItemBarcodeQueryHandler(
    IRepository<ItemBarcode> barcodes,
    IRepository<DigitalScaleSetting> scaleSettings,
    IInternalBarcodeNumberGenerator generator)
    : IRequestHandler<GenerateItemBarcodeQuery, Result<string>>
{
    /// <summary>عدد المحاولات قبل ما نعلن إن التوليد فشل — التصادم نادر جدًا.</summary>
    internal const int MaxAttempts = 20;

    public async Task<Result<string>> Handle(GenerateItemBarcodeQuery request, CancellationToken ct)
    {
        // بادئة الميزان الرقمية: الباركود المولَّد بيبعد عنها عشان مايتقريش كليبل موزون.
        var scale = await scaleSettings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        var avoidPrefix = scale is null ? null : WeighingBarcode.NormalizePrefix(scale.BarcodePrefix);

        var excluded = (request.Exclude ?? [])
            .Select(code => code?.Trim())
            .Where(code => !string.IsNullOrEmpty(code))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var candidate = generator.Next(avoidPrefix);

            if (excluded.Contains(candidate))
            {
                continue;
            }

            // كل الصفوف بتتحسب — حتى باركود صنف محذوف: الفهرس الفريد على العمود عام،
            // فباركود محجوز لصنف محذوف كان هيفشل الحفظ برسالة «سجل مكرر».
            var taken = await barcodes.Query().AnyAsync(b => b.Barcode == candidate, ct);

            if (!taken)
            {
                return Result<string>.Success(candidate);
            }
        }

        return Result<string>.Failure("تعذّر توليد باركود فريد — جرّب مرة أخرى.");
    }
}
