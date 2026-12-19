using System.Text;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يحوّل نص الإيصال (اللي بيبنيه ReceiptRenderer) لبايتات ESC/POS جاهزة للطابعة الحرارية.
/// </summary>
public interface IEscPosReceiptEncoder
{
    /// <summary>ESC @ + اختيار صفحة الترميز + النص بترميز CP1256 (وأمر القطع جاي جوه النص من الـ renderer).</summary>
    byte[] Encode(string text);
}

/// <summary>
/// الترميز: الطابعة الحرارية مش بتفهم UTF-8، فلازم صفحة ترميز عربية.
/// بنستخدم CP1256 (Arabic) ونختارها على الطابعة بأمر ESC t n قبل النص.
/// </summary>
public sealed class EscPosReceiptEncoder : IEscPosReceiptEncoder
{
    /// <summary>رقم صفحة CP1256 في جدول ESC t على طابعات ESC/POS الشائعة 80مم.</summary>
    public const byte ArabicCodePageIndex = 22;

    /// <summary>صفحة ترميز ويندوز المقابلة (Arabic - Windows).</summary>
    public const int ArabicWindowsCodePage = 1256;

    private static readonly byte[] InitializeCommand = { 0x1B, 0x40 };

    private static readonly Encoding ArabicEncoding = CreateArabicEncoding();

    public byte[] Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var body = ArabicEncoding.GetBytes(ArabicReceiptText.ToVisual(text));
        var result = new byte[InitializeCommand.Length + 3 + body.Length];

        InitializeCommand.CopyTo(result, 0);
        result[2] = 0x1B;
        result[3] = 0x74;
        result[4] = ArabicCodePageIndex;
        body.CopyTo(result, 5);

        return result;
    }

    private static Encoding CreateArabicEncoding()
    {
        // صفحات الترميز القديمة (1256 وغيرها) لازم تتسجّل الأول في .NET Core وما بعده.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(ArabicWindowsCodePage);
    }
}
