using System.Linq.Expressions;

namespace BreakSystem.Web.Repositories;

/// <summary>
/// Repositorio genérico de solo-persistencia sobre una entidad. Forma parte de la capa de
/// infraestructura de la Fase 2 (arquitectura): desacopla los controladores/servicios del
/// <c>DbContext</c> concreto y centraliza el acceso a datos para una entidad.
/// </summary>
/// <remarks>
/// El método <see cref="Query"/> devuelve un <see cref="IQueryable{T}"/> para que la capa de
/// aplicación pueda componer filtros, <c>Include</c>, proyecciones y paginación sin traer todo
/// a memoria. La persistencia se confirma a través de <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </remarks>
public interface IRepository<T> where T : class
{
    /// <summary>Consulta componible. <paramref name="tracking"/> = false usa <c>AsNoTracking</c>.</summary>
    IQueryable<T> Query(bool tracking = false);

    /// <summary>Busca por clave primaria simple.</summary>
    Task<T?> GetByIdAsync(object id, CancellationToken ct = default);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    Task<List<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    Task AddAsync(T entity, CancellationToken ct = default);

    void Update(T entity);

    void Remove(T entity);

    void RemoveRange(IEnumerable<T> entities);
}
