namespace CleverSys.Domain.Common;

/// <summary>
/// بيانات الاتصال المشتركة بين العميل والمورد والعملاء.
/// </summary>
public sealed record ContactInfo(string? Address, string? City, string? Phone, string? Mobile);