using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Expedientes;

/// <inheritdoc cref="IExpedienteQueryService" />
public class ExpedienteQueryService : IExpedienteQueryService
{
    private readonly IUnitOfWork _uow;
    private readonly ITenantContext _tenant;

    public ExpedienteQueryService(IUnitOfWork uow, ITenantContext tenant)
    {
        _uow = uow;
        _tenant = tenant;
    }

    public async Task<PagedList<Expediente>> GetPagedAsync(ExpedienteListFilter filter, CancellationToken ct = default)
    {
        var ordered = BuildFilteredQuery(filter);
        return await PagedList<Expediente>.CreateAsync(ordered, filter.Page, filter.PageSize, ct);
    }

    public Task<List<Expediente>> GetForExportAsync(ExpedienteListFilter filter, CancellationToken ct = default)
        => BuildFilteredQuery(filter).ToListAsync(ct);

    /// <summary>
    /// Construye la consulta filtrada, ordenada (más reciente primero) y con los Include
    /// necesarios. La paginación se aplica aparte para poder reutilizarla en exportaciones.
    /// </summary>
    private IQueryable<Expediente> BuildFilteredQuery(ExpedienteListFilter filter)
    {
        var query = _uow.Repository<Expediente>()
            .Query()
            .Include(e => e.TipoExpediente)
            .Include(e => e.IdEstadoNavigation)
            .AsQueryable();

        if (_tenant.IsMultiTenantEnabled && _tenant.TenantId is int tenantId)
        {
            query = query.Where(e => e.IdTenant == tenantId);
        }

        if (!filter.IsAdmin)
        {
            query = filter.IsCliente
                ? query.Where(e => e.IdUsuarioCliente == filter.UserId)
                : query.Where(e => e.IdUsuarioCreador == filter.UserId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            // Contains se traduce a LIKE '%term%' en SQL Server y también es evaluable por el
            // proveedor InMemory, lo que permite probar este servicio sin base de datos real.
            query = query.Where(e =>
                e.CodigoExpediente.Contains(term) ||
                (e.Descripcion != null && e.Descripcion.Contains(term)));
        }

        if (filter.EstadoId is > 0)
        {
            query = query.Where(e => e.IdEstado == filter.EstadoId.Value);
        }

        return query.OrderByDescending(e => e.FechaRegistro);
    }
}
