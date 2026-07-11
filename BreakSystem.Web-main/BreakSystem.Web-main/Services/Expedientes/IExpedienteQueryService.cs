using BreakSystem.Web.Models;

namespace BreakSystem.Web.Services.Expedientes;

/// <summary>
/// Servicio de lectura (lado «query» de un enfoque CQRS-lite) para expedientes. Encapsula la
/// construcción de la consulta filtrada, ordenada y paginada, desacoplándola del controlador.
/// </summary>
public interface IExpedienteQueryService
{
    Task<PagedList<Expediente>> GetPagedAsync(ExpedienteListFilter filter, CancellationToken ct = default);

    /// <summary>Devuelve todos los expedientes que cumplen el filtro (sin paginar), para exportación.</summary>
    Task<List<Expediente>> GetForExportAsync(ExpedienteListFilter filter, CancellationToken ct = default);
}
