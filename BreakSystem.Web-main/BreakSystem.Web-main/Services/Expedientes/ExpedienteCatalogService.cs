using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Expedientes;

public class ExpedienteCatalogService : IExpedienteCatalogService
{
    private readonly IUnitOfWork _uow;

    public ExpedienteCatalogService(IUnitOfWork uow)
    {
        _uow = uow;
    }

    public async Task<IReadOnlyList<SelectListItem>> GetEstadosForSelectAsync(int? selectedId = null, CancellationToken ct = default)
    {
        var items = await _uow.Repository<EstadosExpediente>()
            .Query()
            .Where(e => e.Activo)
            .OrderBy(e => e.OrdenProceso)
            .Select(e => new SelectListItem
            {
                Value = e.IdEstado.ToString(),
                Text = e.NombreEstado,
                Selected = selectedId == e.IdEstado
            })
            .ToListAsync(ct);

        return items;
    }

    public async Task<IReadOnlyList<SelectListItem>> GetTiposForSelectAsync(int? selectedId = null, CancellationToken ct = default)
    {
        var items = await _uow.Repository<TipoExpediente>()
            .Query()
            .Where(t => t.Activo)
            .OrderBy(t => t.Nombre)
            .Select(t => new SelectListItem
            {
                Value = t.IdTipoExpediente.ToString(),
                Text = t.Nombre,
                Selected = selectedId == t.IdTipoExpediente
            })
            .ToListAsync(ct);

        return items;
    }

    public async Task<int?> GetDefaultEstadoIdAsync(CancellationToken ct = default)
    {
        var repo = _uow.Repository<EstadosExpediente>();

        var activo = await repo.Query()
            .Where(e => e.Activo && e.NombreEstado == "Activo")
            .Select(e => (int?)e.IdEstado)
            .FirstOrDefaultAsync(ct);

        if (activo.HasValue) return activo;

        return await repo.Query()
            .Where(e => e.Activo)
            .OrderBy(e => e.OrdenProceso)
            .Select(e => (int?)e.IdEstado)
            .FirstOrDefaultAsync(ct);
    }

    public Task<bool> IsEstadoValidoAsync(int idEstado, CancellationToken ct = default)
        => _uow.Repository<EstadosExpediente>().AnyAsync(e => e.IdEstado == idEstado && e.Activo, ct);

    public Task<bool> IsTipoValidoAsync(int idTipoExpediente, CancellationToken ct = default)
        => _uow.Repository<TipoExpediente>().AnyAsync(t => t.IdTipoExpediente == idTipoExpediente && t.Activo, ct);
}
