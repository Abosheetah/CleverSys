using CleverSys.Domain.Common;

namespace CleverSys.Application.Abstractions;

/// <summary>
/// واجهة المستودع العام — تسريب CRUD للكيانات مع إمكانية الاستعلام.
/// </summary>
public interface IRepository<T> where T : Entity
{
    IQueryable<T> Query();

    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<List<T>> ListAsync(CancellationToken ct = default);

    T Add(T entity);

    Task AddAsync(T entity, CancellationToken ct = default);

    Task<T?> GetAsync(System.Linq.Expressions.Expression<System.Func<T, bool>> predicate, CancellationToken ct = default);

    void Update(T entity);

    void Remove(T entity);
}