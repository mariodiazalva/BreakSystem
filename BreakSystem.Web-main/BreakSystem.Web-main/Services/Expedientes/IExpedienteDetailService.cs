namespace BreakSystem.Web.Services.Expedientes;

/// <summary>
/// Carga agregada del detalle de un expediente (timeline, documentos, cónyuges, pagos).
/// </summary>
public interface IExpedienteDetailService
{
    Task<ExpedienteDetailResult> GetDetailAsync(ExpedienteDetailRequest request, CancellationToken ct = default);
}
