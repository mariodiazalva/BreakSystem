namespace BreakSystem.Web.Services.Expedientes;

/// <summary>
/// Operaciones de escritura (lado «command» de CQRS-lite) sobre expedientes.
/// </summary>
public interface IExpedienteCommandService
{
    Task<ExpedienteCommandResult> CreateAsync(CrearExpedienteCommand command, CancellationToken ct = default);

    Task<ExpedienteCommandResult> UpdateAsync(ActualizarExpedienteCommand command, CancellationToken ct = default);

    /// <summary>Genera EXP-AAAA-### con secuencial numérico correcto y reintentos ante carreras.</summary>
    Task<string> GenerateCodigoAsync(CancellationToken ct = default);
}
