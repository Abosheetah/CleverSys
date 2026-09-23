using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// التصنيفات (رئيسي/فرعي) — علاقة ذاتية: التصنيف الفرعي له ParentId.
/// </summary>
public class Category : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid? ParentId { get; private set; }
    public Category? Parent { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<Category> Children { get; private set; } = [];

    protected Category()
    {
    }

    private Category(string code, string name, Guid? parentId)
    {
        Code = code;
        Name = name;
        ParentId = parentId;
    }

    public static Category Create(string code, string name, Guid? parentId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Category(code, name, parentId);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Touch();
    }

    public void ChangeParent(Guid? parentId)
    {
        if (parentId == Id)
        {
            throw new InvalidOperationException("لا يمكن جعل التصنيف أباً لنفسه.");
        }

        ParentId = parentId;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }
}