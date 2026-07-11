using System.Collections.Concurrent;
using BreakSystem.Web.Data;

namespace BreakSystem.Web.Repositories;

/// <summary>
/// Implementación de <see cref="IUnitOfWork"/> sobre <see cref="ApplicationDbContext"/>.
/// Registra los repositorios de forma perezosa y reutiliza la misma instancia de contexto
/// (scoped) para garantizar el seguimiento de cambios coherente.
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _context;
    private readonly ConcurrentDictionary<Type, object> _repositories = new();

    public UnitOfWork(ApplicationDbContext context)
    {
        _context = context;
    }

    public IRepository<T> Repository<T>() where T : class
        => (IRepository<T>)_repositories.GetOrAdd(typeof(T), _ => new EfRepository<T>(_context));

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);
}
