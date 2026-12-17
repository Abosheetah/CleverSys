namespace CleverSys.Application.Features.Printing.Dtos;

/// <summary>
/// المحتوى النصي الذي يُطبع على الملصق. أي حقل فاضي يُطبع سطراً فارغاً
/// بدل ما يكسر بناء أوامر ZPL — الملصق يفضل صالحاً للطباعة في كل الحالات.
/// </summary>
public sealed record LabelContent(
    string? Name = null,
    decimal? Price = null,
    DateOnly? ExpiryDate = null,
    string? LotNumber = null);
