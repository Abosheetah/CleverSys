using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// المخزن — بيتم تخزين الأصناف فيه، ولكل مخزن رصيد مخزني مستقل للصنف.
/// </summary>
public class Warehouse : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Address { get; private set; }
    public bool IsActive { get; private set; } = true;

    /// <summary>الفرع الذي يتبع له المخزن — يُستخدم لحل بيانات ترويسة الفرع عند الطباعة.</summary>
    public Guid? BranchId { get; private set; }
    public Branch? Branch { get; private set; }

    public ICollection<ItemWarehouseStock> Stocks { get; private set; } = [];

    protected Warehouse()
    {
    }

    private Warehouse(string code, string name, string? address)
    {
        Code = code;
        Name = name;
        Address = address;
    }

    public static Warehouse Create(string code, string name, string? address = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Warehouse(code, name, address);
    }

    public void Update(string name, string? address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Address = address;
        Touch();
    }

    /// <summary>ربط المخزن بفرع (أو فك الربط بتمرير null) — يعتمد حل ترويسة الإيصال عليه.</summary>
    public void AssignToBranch(Guid? branchId)
    {
        BranchId = branchId;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }
}