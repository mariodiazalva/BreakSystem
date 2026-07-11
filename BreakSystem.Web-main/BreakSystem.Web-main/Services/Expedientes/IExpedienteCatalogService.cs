using Microsoft.AspNetCore.Mvc.Rendering;

namespace BreakSystem.Web.Services.Expedientes;

/// <summary>
/// Catálogos de referencia para formularios de expedientes (tipos, estados).
/// Centraliza consultas repetidas que antes vivían en el controlador.
/// </summary>
public interface IExpedienteCatalogService
{
    Task<IReadOnlyList<SelectListItem>> GetEstadosForSelectAsync(int? selectedId = null, CancellationToken ct = default);

    Task<IReadOnlyList<SelectListItem>> GetTiposForSelectAsync(int? selectedId = null, CancellationToken ct = default);

    /// <summary>Estado «Activo» o, si no existe, el primero activo por orden de proceso.</summary>
    Task<int?> GetDefaultEstadoIdAsync(CancellationToken ct = default);

    Task<bool> IsEstadoValidoAsync(int idEstado, CancellationToken ct = default);

    Task<bool> IsTipoValidoAsync(int idTipoExpediente, CancellationToken ct = default);
}
