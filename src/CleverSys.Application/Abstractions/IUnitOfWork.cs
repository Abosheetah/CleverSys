using CleverSys.Domain.Common;

namespace CleverSys.Application.Abstractions;

/// <summary>
/// وحدة العمل — تجميع الحفظ في معاملة واحدة + بدء معاملات صريحة.
/// </summary>
public interface IUnitOfWork
{
    IRepository<T> Repository<T>() where T : Entity;
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    void ClearChanges();

    Task<ITransaction> BeginTransactionAsync(CancellationToken ct = default);
}