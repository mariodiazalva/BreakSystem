using System.Linq.Expressions;
using BreakSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Repositories;

/// <summary>
/// Implementación de <see cref="IRepository{T}"/> sobre Entity Framework Core.
/// Comparte la misma instancia (scoped) de <see cref="ApplicationDbContext"/> que el
/// <see cref="UnitOfWork"/>, de modo que los cambios se confirman de forma atómica.
/// </summary>
public class EfRepository<T> : IRepository<T> where T : class
{
    private readonly DbSet<T> _set;

    public EfRepository(ApplicationDbContext context)
    {
        _set = context.Set<T>();
    }

    public IQueryable<T> Query(bool tracking = false)
        => tracking ? _set : _set.AsNoTracking();

    public async Task<T?> GetByIdAsync(object id, CancellationToken ct = default)
        => await _set.FindAsync(new[] { id }, ct);

    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => _set.FirstOrDefaultAsync(predicate, ct);

    public Task<List<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
        => (predicate is null ? _set.AsNoTracking() : _set.AsNoTracking().Where(predicate)).ToListAsync(ct);

    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => _set.AnyAsync(predicate, ct);

    public async Task AddAsync(T entity, CancellationToken ct = default)
        => await _set.AddAsync(entity, ct);

    public void Update(T entity) => _set.Update(entity);

    public void Remove(T entity) => _set.Remove(entity);

    public void RemoveRange(IEnumerable<T> entities) => _set.RemoveRange(entities);
}
