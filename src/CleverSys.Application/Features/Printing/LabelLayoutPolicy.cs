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
}
