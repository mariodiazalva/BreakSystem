namespace BreakSystem.Web.Repositories;

/// <summary>
/// Unidad de trabajo: agrupa los repositorios que comparten el mismo contexto y confirma
/// todos los cambios en una sola transacción lógica mediante <see cref="SaveChangesAsync"/>.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Obtiene (o crea y cachea) el repositorio de la entidad indicada.</summary>
    IRepository<T> Repository<T>() where T : class;

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
