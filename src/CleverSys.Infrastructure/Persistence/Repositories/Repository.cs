using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace CleverSys.Infrastructure.Persistence.Repositories;

public sealed class Repository<T>(AppDbContext context) : IRepository<T>
    where T : Entity
{
    private readonly DbSet<T> _set = context.Set<T>();

    public IQueryable<T> Query() => _set.AsQueryable();

    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _set.FindAsync([id], ct).AsTask();

    public Task<List<T>> ListAsync(CancellationToken ct = default) =>
        _set.ToListAsync(ct);

    public T Add(T entity) => _set.Add(entity).Entity;

    public async Task AddAsync(T entity, CancellationToken ct = default)
    {
        await _set.AddAsync(entity, ct);
    }

    public async Task<T?> GetAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        return await _set.FirstOrDefaultAsync(predicate, ct);
    }

    public void Update(T entity) => _set.Update(entity);

    public void Remove(T entity) => _set.Remove(entity);
}