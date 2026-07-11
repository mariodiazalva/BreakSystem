using System.Text;
using BreakSystem.Web.Data;
using BreakSystem.Web.Services.Ai.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Ai;

/// <summary>Arma contexto del sistema para que OpenAI responda con datos reales.</summary>
public sealed class JarvisContextBuilder
{
    private readonly ApplicationDbContext _db;

    public JarvisContextBuilder(ApplicationDbContext db) => _db = db;

    public async Task<string> BuildAsync(JarvisContext ctx, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Contexto del usuario y del sistema:");

        if (ctx.IsAuthenticated)
        {
            var rol = ctx.IsAdmin ? "Administrador" : ctx.IsStaff ? "Asistente" : "Usuario";
            sb.AppendLine($"- Usuario: {ctx.UserName ?? "desconocido"} ({rol})");
        }
        else
        {
            sb.AppendLine("- Usuario: no autenticado (solo puede recibir guías generales)");
        }

        if (!string.IsNullOrWhiteSpace(ctx.Path))
        {
            sb.AppendLine($"- Página actual: {ctx.Path}");
        }

        if (ctx.IsAuthenticated && ctx.UserId is not null)
        {
            var userId = ctx.UserId.Value;
            var expedientesQuery = _db.Expedientes.AsNoTracking().Where(e => e.Activo);
            if (!ctx.IsAdmin)
            {
                expedientesQuery = expedientesQuery.Where(e => e.IdUsuarioCreador == userId);
            }

            var totalExp = await expedientesQuery.CountAsync(ct);
            sb.AppendLine($"- Expedientes activos: {totalExp}");

            var pendientesQuery = _db.DocumentosPendientesAprobacion.AsNoTracking()
                .Where(d => d.Estado == "Pendiente");
            if (!ctx.IsAdmin)
            {
                pendientesQuery = pendientesQuery.Where(d => d.IdUsuarioEnvia == userId);
            }

            var pendientes = await pendientesQuery.CountAsync(ct);
            sb.AppendLine($"- Documentos pendientes de aprobación: {pendientes}");

            var notifSinLeer = await _db.Notificaciones.AsNoTracking()
                .CountAsync(n => n.IdUsuario == userId && !n.Leida, ct);
            sb.AppendLine($"- Notificaciones sin leer: {notifSinLeer}");

            var proximoEvento = await _db.EventosCalendario.AsNoTracking()
                .Where(e => e.IdUsuario == userId && e.Activo && e.FechaInicio >= DateTime.Now)
                .OrderBy(e => e.FechaInicio)
                .Select(e => new { e.Titulo, e.FechaInicio })
                .FirstOrDefaultAsync(ct);

            if (proximoEvento is not null)
            {
                sb.AppendLine($"- Próximo evento: {proximoEvento.Titulo} ({proximoEvento.FechaInicio:yyyy-MM-dd HH:mm})");
            }
        }

        sb.AppendLine();
        sb.AppendLine("Módulos: Expedientes, Documentos, Calendario, Notificaciones, Pagos, Usuarios (admin).");
        sb.AppendLine("Rutas útiles: /Expedientes, /Documentos/EnviarDocumento, /Calendario, /Pagos, /Admin.");

        return sb.ToString();
    }
}
