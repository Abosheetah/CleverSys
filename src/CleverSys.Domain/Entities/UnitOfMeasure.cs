using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// وحدة القياس (قطعة، كرتونة، بالة، باكيت...). تُستخدم كمرجع وتُربط بكل صنف عبر ItemUnit مع معامل تحويل.
/// </summary>
public class UnitOfMeasure : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Abbreviation { get; private set; }
    public bool IsBaseUnit { get; private set; }
    public bool IsActive { get; private set; } = true;

    protected UnitOfMeasure()
    {
    }

    private UnitOfMeasure(string name, string? abbreviation, bool isBaseUnit)
    {
        Name = name;
        Abbreviation = abbreviation;
        IsBaseUnit = isBaseUnit;
    }

    public static UnitOfMeasure Create(string name, string? abbreviation = null, bool isBaseUnit = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new UnitOfMeasure(name, abbreviation, isBaseUnit);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }
}