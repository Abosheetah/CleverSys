using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// العملة (مثال: الجنيه المصري، الدولار...). العملة الأساسية هي الافتراضية للنظام.
/// </summary>
public class Currency : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Symbol { get; private set; } = string.Empty;
    public int DecimalPlaces { get; private set; } = 2;
    public bool IsBase { get; private set; }
    public decimal ExchangeRate { get; private set; } = 1m;
    public bool IsActive { get; private set; } = true;

    protected Currency()
    {
    }

    private Currency(string code, string name, string symbol, bool isBase, int decimalPlaces = 2)
    {
        Code = code;
        Name = name;
        Symbol = symbol;
        IsBase = isBase;
        DecimalPlaces = decimalPlaces;
    }

    public static Currency Create(string code, string name, string symbol, bool isBase, int decimalPlaces = 2)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Currency(code, name, symbol, isBase, decimalPlaces);
    }

    public void SetExchangeRate(decimal rate)
    {
        if (rate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), "سعر الصرف يجب أن يكون أكبر من صفر.");
        }

        ExchangeRate = rate;
        Touch();
    }

    public void SetAsBase(bool isBase)
    {
        IsBase = isBase;
        ExchangeRate = 1m;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }
}