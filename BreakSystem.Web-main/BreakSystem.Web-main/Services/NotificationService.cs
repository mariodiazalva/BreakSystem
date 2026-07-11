using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Email;
using Microsoft.EntityFrameworkCore;
namespace BreakSystem.Web.Services;

public interface INotificationService
{
    Task SincronizarAlertasAsync(int userId, bool esAdmin, CancellationToken ct = default);

    Task<NotificacionResumenDto> GetResumenAsync(int userId, bool esAdmin, CancellationToken ct = default);

    Task<bool> MarcarLeidaAsync(int userId, int idNotificacion, CancellationToken ct = default);

    Task MarcarTodasLeidasAsync(int userId, CancellationToken ct = default);

    Task NotificarDocumentoEstadoAsync(
        int idUsuarioDestino,
        string estado,
        string nombreArchivo,
        int? idExpediente,
        CancellationToken ct = default);

    /// <summary>
    /// Tras subir un documento: notificación instantánea a administradores, alertas del remitente y resumen admin.
    /// </summary>
    Task NotificarDocumentoSubidoAsync(
        int idUsuarioSube,
        bool esAdminQuienSube,
        int idDocumentoPendiente,
        string nombreArchivo,
        string codigoExpediente,
        int idExpediente,
        CancellationToken ct = default);

    /// <summary>
    /// Recalcula la alerta de documentos pendientes para cada administrador y empuja en tiempo real.
    /// </summary>
    Task ActualizarAlertasAdminsAsync(CancellationToken ct = default);
}

public class NotificationService : INotificationService
{
    private const int DiasAudienciaAlerta = 7;
    private const int MaxItemsResumen = 8;

    private readonly ApplicationDbContext _db;
    private readonly INotificationRealtimePublisher _realtime;
    private readonly IUserEmailNotificationService _emailNotify;

    public NotificationService(
        ApplicationDbContext db,
        INotificationRealtimePublisher realtime,
        IUserEmailNotificationService emailNotify)
    {
        _db = db;
        _realtime = realtime;
        _emailNotify = emailNotify;
    }

    public async Task SincronizarAlertasAsync(int userId, bool esAdmin, CancellationToken ct = default)
    {
        var hoy = DateTime.Today;
        var limiteAudiencia = hoy.AddDays(DiasAudienciaAlerta);

        if (esAdmin)
        {
            var pendientes = await _db.DocumentosPendientesAprobacion
                .CountAsync(d => d.Estado == "Pendiente", ct);

            if (pendientes > 0)
            {
                await UpsertAsync(userId, "DocumentoPendiente", null,
                    "Documentos por revisar",
                    pendientes == 1
                        ? "Hay 1 documento pendiente de aprobación."
                        : $"Hay {pendientes} documentos pendientes de aprobación.",
                    "/Admin/DocumentosPendientes?estado=Pendiente",
                    ct);
            }
            else
            {
                await ArchivarPorTipoAsync(userId, "DocumentoPendiente", null, ct);
            }
        }
        else
        {
            var misPendientes = await _db.DocumentosPendientesAprobacion
                .CountAsync(d => d.IdUsuarioEnvia == userId && d.Estado == "Pendiente", ct);

            var enlacePendientes = await IsClienteAsync(userId, ct)
                ? "/Documentos/MisDocumentos?estado=Pendiente"
                : "/Admin/DocumentosPendientes?estado=Pendiente";

            if (misPendientes > 0)
            {
                await UpsertAsync(userId, "DocumentoPendiente", null,
                    "Documentos en revisión",
                    misPendientes == 1
                        ? "Tienes 1 documento en espera de confirmación."
                        : $"Tienes {misPendientes} documentos en espera de confirmación.",
                    enlacePendientes,
                    ct);
            }
            else
            {
                await ArchivarPorTipoAsync(userId, "DocumentoPendiente", null, ct);
            }
        }

        var queryExp = _db.Expedientes
            .AsNoTracking()
            .Where(e => e.Activo && e.FechaAudiencia.HasValue
                && e.FechaAudiencia.Value.Date >= hoy
                && e.FechaAudiencia.Value.Date <= limiteAudiencia);

        if (!esAdmin)
        {
            queryExp = queryExp.Where(e =>
                e.IdUsuarioCreador == userId || e.IdUsuarioCliente == userId);
        }

        var audiencias = await queryExp
            .Select(e => new { e.IdExpediente, e.CodigoExpediente, Fecha = e.FechaAudiencia!.Value })
            .ToListAsync(ct);

        var idsAudienciaActivos = audiencias.Select(a => a.IdExpediente).ToHashSet();

        foreach (var a in audiencias)
        {
            var dias = (a.Fecha.Date - hoy).Days;
            var cuando = dias == 0 ? "hoy" : dias == 1 ? "mañana" : $"en {dias} días";

            await UpsertAsync(userId, "AudienciaProxima", a.IdExpediente,
                $"Audiencia {cuando}",
                $"El expediente {a.CodigoExpediente} tiene audiencia el {a.Fecha:dd/MM/yyyy}.",
                $"/Expedientes/Details/{a.IdExpediente}",
                ct);
        }

        // Audiencias ya pasadas o fuera de ventana: archivar alertas obsoletas.
        var audienciasObsoletas = await _db.Notificaciones
            .Where(n => n.IdUsuario == userId
                && n.Tipo == "AudienciaProxima"
                && !n.Leida
                && n.ReferenciaId != null
                && !idsAudienciaActivos.Contains(n.ReferenciaId.Value))
            .Select(n => n.IdNotificacion)
            .ToListAsync(ct);

        if (audienciasObsoletas.Count > 0)
        {
            await _db.Notificaciones
                .Where(n => audienciasObsoletas.Contains(n.IdNotificacion))
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true), ct);
        }

        await EliminarDuplicadosAsync(userId, ct);
    }

    public async Task<NotificacionResumenDto> GetResumenAsync(int userId, bool esAdmin, CancellationToken ct = default)
    {
        await SincronizarAlertasAsync(userId, esAdmin, ct);

        var items = await _db.Notificaciones
            .AsNoTracking()
            .Where(n => n.IdUsuario == userId && !n.Leida)
            .OrderByDescending(n => n.FechaCreacion)
            .Take(MaxItemsResumen)
            .Select(n => new NotificacionItemDto
            {
                Id = n.IdNotificacion,
                Titulo = n.Titulo,
                Mensaje = n.Mensaje,
                Enlace = n.Enlace,
                Tipo = n.Tipo,
                Leida = n.Leida,
                FechaCreacion = n.FechaCreacion,
            })
            .ToListAsync(ct);

        foreach (var item in items)
        {
            item.TiempoRelativo = FormatearTiempoRelativo(item.FechaCreacion);
        }

        var noLeidas = await _db.Notificaciones
            .CountAsync(n => n.IdUsuario == userId && !n.Leida, ct);

        return new NotificacionResumenDto
        {
            NoLeidas = noLeidas,
            Items = items,
        };
    }

    public async Task<bool> MarcarLeidaAsync(int userId, int idNotificacion, CancellationToken ct = default)
    {
        var updated = await _db.Notificaciones
            .Where(x => x.IdNotificacion == idNotificacion && x.IdUsuario == userId && !x.Leida)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true), ct);

        if (updated > 0)
        {
            await _realtime.NotifyUserAsync(userId, ct);
        }

        return updated > 0;
    }

    public async Task MarcarTodasLeidasAsync(int userId, CancellationToken ct = default)
    {
        var updated = await _db.Notificaciones
            .Where(n => n.IdUsuario == userId && !n.Leida)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true), ct);

        if (updated > 0)
        {
            await _realtime.NotifyUserAsync(userId, ct);
        }
    }

    public async Task NotificarDocumentoEstadoAsync(
        int idUsuarioDestino,
        string estado,
        string nombreArchivo,
        int? idExpediente,
        CancellationToken ct = default)
    {
        var aprobado = estado.Equals("Aprobado", StringComparison.OrdinalIgnoreCase);
        var titulo = aprobado ? "Documento aprobado" : "Documento rechazado";
        var mensaje = aprobado
            ? $"Tu documento «{nombreArchivo}» fue aprobado."
            : $"Tu documento «{nombreArchivo}» fue rechazado.";

        var tipo = aprobado ? "DocumentoAprobado" : "DocumentoRechazado";
        var enlace = "/Admin/DocumentosPendientes";

        // Eventos puntuales: siempre nueva fila (no reutilizar la de sistema).
        _db.Notificaciones.Add(new Notificacion
        {
            IdUsuario = idUsuarioDestino,
            Titulo = titulo,
            Mensaje = mensaje,
            Enlace = enlace,
            Tipo = tipo,
            ReferenciaId = idExpediente,
            Leida = false,
            FechaCreacion = DateTime.Now,
        });

        await _db.SaveChangesAsync(ct);
        await _realtime.NotifyUserAsync(idUsuarioDestino, ct);

        var emailSubject = aprobado
            ? $"Documento aprobado · {nombreArchivo}"
            : $"Documento rechazado · {nombreArchivo}";
        await _emailNotify.TryNotifyAsync(
            idUsuarioDestino,
            emailSubject,
            $"<p>{mensaje}</p><p>Revise el estado en BreakSystem.</p>",
            ct);
    }

    public async Task NotificarDocumentoSubidoAsync(
        int idUsuarioSube,
        bool esAdminQuienSube,
        int idDocumentoPendiente,
        string nombreArchivo,
        string codigoExpediente,
        int idExpediente,
        CancellationToken ct = default)
    {
        if (!esAdminQuienSube)
        {
            await SincronizarAlertasAsync(idUsuarioSube, esAdmin: false, ct);
            await _realtime.NotifyUserAsync(idUsuarioSube, ct);
        }

        await NotificarAdminsNuevoDocumentoAsync(
            idDocumentoPendiente,
            idUsuarioSube,
            nombreArchivo,
            codigoExpediente,
            idExpediente,
            ct);

        await ActualizarAlertasAdminsAsync(ct);
    }

    private async Task NotificarAdminsNuevoDocumentoAsync(
        int idDocumentoPendiente,
        int idUsuarioEnvia,
        string nombreArchivo,
        string codigoExpediente,
        int idExpediente,
        CancellationToken ct)
    {
        var adminIds = await GetAdminUserIdsAsync(ct);
        if (adminIds.Count == 0)
        {
            return;
        }

        var remitente = await _db.Usuarios
            .AsNoTracking()
            .Where(u => u.IdUsuario == idUsuarioEnvia)
            .Select(u => u.Nombre)
            .FirstOrDefaultAsync(ct) ?? "Usuario";

        var titulo = "Nuevo documento por revisar";
        var mensaje = $"«{nombreArchivo}» enviado por {remitente} (exp. {codigoExpediente}).";
        var enlace = "/Admin/DocumentosPendientes?estado=Pendiente";

        foreach (var adminId in adminIds)
        {
            if (adminId == idUsuarioEnvia)
            {
                continue;
            }

            _db.Notificaciones.Add(new Notificacion
            {
                IdUsuario = adminId,
                Titulo = titulo,
                Mensaje = mensaje,
                Enlace = enlace,
                Tipo = "DocumentoNuevo",
                ReferenciaId = idDocumentoPendiente,
                Leida = false,
                FechaCreacion = DateTime.Now,
            });
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ActualizarAlertasAdminsAsync(CancellationToken ct = default)
    {
        var adminIds = await GetAdminUserIdsAsync(ct);
        if (adminIds.Count == 0)
        {
            return;
        }

        foreach (var adminId in adminIds)
        {
            await SincronizarAlertasAsync(adminId, esAdmin: true, ct);
        }

        await _realtime.NotifyAdminsAsync(ct);
    }

    private async Task<List<int>> GetAdminUserIdsAsync(CancellationToken ct) =>
        await _db.Usuarios
            .AsNoTracking()
            .Where(u => u.Activo && u.IdRolNavigation.NombreRol == RoleNames.Administrador)
            .Select(u => u.IdUsuario)
            .ToListAsync(ct);

    private async Task<bool> IsClienteAsync(int userId, CancellationToken ct) =>
        await (from u in _db.Usuarios.AsNoTracking()
               join r in _db.Roles.AsNoTracking() on u.IdRol equals r.IdRol
               where u.IdUsuario == userId && r.NombreRol == RoleNames.Cliente
               select u).AnyAsync(ct);

    /// <summary>
    /// Actualiza o crea una alerta de sistema. Si el usuario ya la leyó, no se vuelve a marcar
    /// como no leída salvo que cambie el mensaje (p. ej. sube el número de pendientes).
    /// </summary>
    private async Task UpsertAsync(
        int userId,
        string tipo,
        int? referenciaId,
        string titulo,
        string mensaje,
        string enlace,
        CancellationToken ct)
    {
        var existente = await _db.Notificaciones
            .Where(n => n.IdUsuario == userId && n.Tipo == tipo && n.ReferenciaId == referenciaId)
            .OrderByDescending(n => n.FechaCreacion)
            .FirstOrDefaultAsync(ct);

        if (existente != null)
        {
            var contenidoCambio = existente.Titulo != titulo
                || existente.Mensaje != mensaje
                || existente.Enlace != enlace;

            if (!contenidoCambio)
            {
                return;
            }

            existente.Titulo = titulo;
            existente.Mensaje = mensaje;
            existente.Enlace = enlace;
            existente.FechaCreacion = DateTime.Now;

            // Reactivar siempre que cambie el contenido (p. ej. más documentos pendientes).
            existente.Leida = false;

            await _db.SaveChangesAsync(ct);
            return;
        }

        _db.Notificaciones.Add(new Notificacion
        {
            IdUsuario = userId,
            Titulo = titulo,
            Mensaje = mensaje,
            Enlace = enlace,
            Tipo = tipo,
            ReferenciaId = referenciaId,
            Leida = false,
            FechaCreacion = DateTime.Now,
        });

        await _db.SaveChangesAsync(ct);
    }

    private async Task ArchivarPorTipoAsync(int userId, string tipo, int? referenciaId, CancellationToken ct)
    {
        await _db.Notificaciones
            .Where(n => n.IdUsuario == userId
                && n.Tipo == tipo
                && n.ReferenciaId == referenciaId
                && !n.Leida)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true), ct);
    }

    /// <summary>
    /// Limpia filas duplicadas históricas (mismo usuario, tipo y referencia).
    /// </summary>
    private async Task EliminarDuplicadosAsync(int userId, CancellationToken ct)
    {
        var todas = await _db.Notificaciones
            .Where(n => n.IdUsuario == userId)
            .OrderByDescending(n => n.FechaCreacion)
            .Select(n => new { n.IdNotificacion, n.Tipo, n.ReferenciaId })
            .ToListAsync(ct);

        var vistos = new HashSet<string>();
        var idsEliminar = new List<int>();

        foreach (var n in todas)
        {
            var key = $"{n.Tipo}|{n.ReferenciaId}";
            if (!vistos.Add(key))
            {
                idsEliminar.Add(n.IdNotificacion);
            }
        }

        if (idsEliminar.Count == 0)
        {
            return;
        }

        await _db.Notificaciones
            .Where(n => idsEliminar.Contains(n.IdNotificacion))
            .ExecuteDeleteAsync(ct);
    }

    private static string FormatearTiempoRelativo(DateTime fecha)
    {
        var diff = DateTime.Now - fecha;
        if (diff.TotalMinutes < 1) return "Ahora";
        if (diff.TotalMinutes < 60) return $"Hace {(int)diff.TotalMinutes} min";
        if (diff.TotalHours < 24) return $"Hace {(int)diff.TotalHours} h";
        if (diff.TotalDays < 7) return $"Hace {(int)diff.TotalDays} d";
        return fecha.ToString("dd/MM/yyyy");
    }
}
