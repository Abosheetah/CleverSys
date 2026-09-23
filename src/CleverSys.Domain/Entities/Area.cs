using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// المنطقة / الخط — تقسيم العملاء والموردين حسب المناطق الجغرافية أو خطوط البيع.
/// </summary>
public class Area : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    protected Area()
    {
    }

    private Area(string code, string name, string? description)
    {
        Code = code;
        Name = name;
        Description = description;
    }

    public static Area Create(string code, string name, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Area(code, name, description);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Touch();
    }

    public void SetDescription(string? description)
    {
        Description = description;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }
}