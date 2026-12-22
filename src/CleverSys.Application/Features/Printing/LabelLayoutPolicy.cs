namespace CleverSys.Application.Features.Printing;

/// <summary>
/// حساب مكان الباركود جوه الملصق. القالب ممكن يطلب ارتفاع باركود أكبر من الملصق نفسه
/// (300 نقطة على ملصق 40 مم)، وساعتها الباركود بياخد الملصق كله والنص بيتحسب بره الحدود —
/// يعني ملصق بباركود كبير من غير اسم ولا سعر، واللي تحته من الاستيكر اللي بعده.
/// </summary>
public static class LabelLayoutPolicy
{
    /// <summary>أقل مساحة نحجزها لسطر نص واحد تحت الباركود، بالنقاط.</summary>
    public const int MinTextRoomDots = 32;

    /// <summary>أقل ارتفاع مقبول للباركود، بالنقاط (أقل من كده مش بيتقري).</summary>
    public const int MinBarcodeHeightDots = 10;

    /// <summary>
    /// بيرجع ارتفاع الباركود اللي يسمح بسطر نص واحد على الأقل جوه الملصق،
    /// ولو المساحة المتاحة أقل من الحد الأدنى بيرجع الحد الأدنى.
    /// </summary>
    public static int FitBarcodeHeight(int labelHeightDots, int y, int requestedHeight, int minTextRoomDots = MinTextRoomDots)
    {
        var available = labelHeightDots - y - minTextRoomDots;
        var height = Math.Max(MinBarcodeHeightDots, requestedHeight);
        return Math.Max(MinBarcodeHeightDots, Math.Min(height, available));
    }

    /// <summary>نسبة ارتفاع الملصق اللي ياخدها الباركود لما يكون فيه صورة نص تحته.</summary>
    public const double GraphicBarcodeShare = 0.60;

    /// <summary>
    /// ارتفاع الباركود في الملصق اللي فيه صورة نص: الباركود ياخد ~60% من المساحة المتاحة،
    /// والباقي للنص. لو صورة النص طويلة الباركود ينقص عشان النص ما يتقطعش، وبحد أدنى ربع المساحة.
    /// </summary>
    public static int PlanGraphicBarcodeHeight(int usableDots, int textHeightDots, int gapDots, int requestedHeight)
    {
        var requested = Math.Max(MinBarcodeHeightDots, requestedHeight);
        if (usableDots <= 0)
        {
            return requested;
        }

        var desired = (int)Math.Round(usableDots * GraphicBarcodeShare);
        var roomForBarcode = usableDots - gapDots - textHeightDots;
        var height = Math.Min(desired, roomForBarcode);
        var floor = Math.Max(MinBarcodeHeightDots, usableDots / 4);

        return Math.Max(floor, Math.Min(height, usableDots - gapDots));
    }

    /// <summary>
    /// الحقول اللي تتطبع فعلًا: ترتيب القالب ناقص الحقول اللي المستخدم شال علامتها في شاشة القالب.
    /// الاسم والباركود مالهمش checkbox — بيتطبعوا دايماً لو موجودين في الترتيب.
    /// </summary>
    public static IReadOnlyList<string> VisibleFields(
        string fieldOrder,
        bool includePrice,
        bool includeExpiryDate,
        bool includeWarehouse,
        bool includeLocation)
    {
        var fields = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in (fieldOrder ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var field = raw.ToLowerInvariant();
            if (!seen.Add(field))
            {
                continue;
            }

            if (field == "price" && !includePrice) continue;
            if (field == "expiry" && !includeExpiryDate) continue;
            if (field == "warehouse" && !includeWarehouse) continue;
            if (field == "location" && !includeLocation) continue;

            fields.Add(field);
        }

        return fields;
    }
}
