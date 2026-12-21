using CleverSys.Domain.Common;

namespace CleverSys.Application.Services.Barcode;

/// <summary>
/// مصدر رقم الباركود المرشّح للصنف. بيفضل نطاق الاستخدام الداخلي (200–299) وبيبعد عن
/// بادئة الميزان الرقمية. التأكد إن الرقم مش مستخدم مسؤولية اللي بيطلبه، مش المولّد.
/// </summary>
public interface IInternalBarcodeNumberGenerator
{
    /// <param name="avoidTwoDigitPrefix">بادئة الميزان اللي لازم الباركود يبعد عنها (اختياري).</param>
    string Next(string? avoidTwoDigitPrefix = null);
}

/// <summary>توليد EAN-13 من نطاق الاستخدام الداخلي بأرقام عشوائية.</summary>
public sealed class InternalBarcodeNumberGenerator : IInternalBarcodeNumberGenerator
{
    public string Next(string? avoidTwoDigitPrefix = null) =>
        InternalBarcode.Generate(Random.Shared, avoidTwoDigitPrefix);
}
