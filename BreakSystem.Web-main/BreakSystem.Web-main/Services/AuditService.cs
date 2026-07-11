using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services;

/// <summary>
/// Escribe entradas en la tabla <c>Historiales</c> sin bloquear la operación principal:
/// los errores se registran pero nunca se propagan al controlador.
/// </summary>
public interface IAuditService
{
    Task LogAsync(int? idUsuario, int? idExpediente, string accion, CancellationToken ct = default);

    /// <summary>Auditoría del sistema (no requiere expediente). Se persiste en <c>AuditoriaGlobal</c>.</summary>
    Task LogSystemAsync(
        int? idUsuario,
        string modulo,
        string accion,
        string? detalle = null,
        int? idExpediente = null,
        string? ipAddress = null,
        CancellationToken ct = default);
}

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<AuditService> _logger;

    public AuditService(ApplicationDbContext db, ILogger<AuditService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task LogAsync(int? idUsuario, int? idExpediente, string accion, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(accion))
        {
            return;
        }

        // El esquema actual exige IdUsuario e IdExpediente NOT NULL; si no contamos con ellos,
        // omitimos para no romper la operación principal.
        if (idUsuario is null or 0 || idExpediente is null or 0)
        {
            _logger.LogDebug("Audit omitido (faltan IdUsuario/IdExpediente): {Accion}", accion);
            return;
        }

        try
        {
            var item = new Historiale
            {
                IdUsuario = idUsuario.Value,
                IdExpediente = idExpediente.Value,
                Accion = accion.Length > 200 ? accion[..200] : accion,
                Fecha = DateTime.Now
            };

            _db.Historiales.Add(item);
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "No se pudo escribir auditoría: {Accion}", accion);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error inesperado escribiendo auditoría: {Accion}", accion);
        }
    }

    public async Task LogSystemAsync(
        int? idUsuario,
        string modulo,
        string accion,
        string? detalle = null,
        int? idExpediente = null,
        string? ipAddress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(accion))
        {
            return;
        }

        try
        {
            var item = new AuditoriaGlobal
            {
                IdUsuario = idUsuario is > 0 ? idUsuario : null,
                IdExpediente = idExpediente is > 0 ? idExpediente : null,
                Modulo = string.IsNullOrWhiteSpace(modulo) ? "Sistema" : modulo.Trim()[..Math.Min(modulo.Trim().Length, 50)],
                Accion = accion.Length > 200 ? accion[..200] : accion,
                Detalle = detalle is { Length: > 0 }
                    ? (detalle.Length > 500 ? detalle[..500] : detalle)
                    : null,
                IpAddress = ipAddress is { Length: > 0 }
                    ? (ipAddress.Length > 45 ? ipAddress[..45] : ipAddress)
                    : null,
                Fecha = DateTime.Now,
            };

            _db.AuditoriaGlobal.Add(item);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo escribir auditoría global: {Accion}", accion);
        }
    }
}
