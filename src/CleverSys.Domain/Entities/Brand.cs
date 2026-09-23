using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// العلامة التجارية للصنف (مثال: كوكاكولا، توشيبا...).
/// </summary>
public class Brand : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    protected Brand()
    {
    }

    private Brand(string code, string name)
    {
        Code = code;
        Name = name;
    }

    public static Brand Create(string code, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Brand(code, name);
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