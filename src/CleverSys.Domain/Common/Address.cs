namespace CleverSys.Domain.Common;

/// <summary>
/// العنوان الهيكلي لملف الشركة / الفرع — يُطبع في ترويسة المستندات القانونية.
/// يفصل بين السطر الأول والثاني والمدينة والمحافظة والرمز البريدي والدولة.
/// </summary>
public sealed record Address(
    string? Line1,
    string? Line2,
    string City,
    string? Governorate,
    string? PostalCode,
    string Country) : ValueObject
{
    public static Address Create(
        string city,
        string country,
        string? line1 = null,
        string? line2 = null,
        string? governorate = null,
        string? postalCode = null)
    {
        if (string.IsNullOrWhiteSpace(city))
        {
            throw new ArgumentException("المدينة مطلوبة.", nameof(city));
        }

        if (string.IsNullOrWhiteSpace(country))
        {
            throw new ArgumentException("الدولة مطلوبة.", nameof(country));
        }

        return new Address(
            Normalize(line1, 200),
            Normalize(line2, 200),
            city.Trim(),
            Normalize(governorate, 100),
            Normalize(postalCode, 20),
            country.Trim());
    }

    public override string ToString() =>
        string.Join(", ",
            new[] { Line1, Line2, City, Governorate, PostalCode, Country }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string? Normalize(string? value, int maxLength)
    {
        value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (value is not null && value.Length > maxLength)
        {
            throw new ArgumentException($"الحد الأقصى {maxLength} حرفاً.", nameof(value));
        }

        return value;
    }
}