using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services;

public class CalendarService : ICalendarService
{
    private static readonly Dictionary<string, string> ColoresExpediente = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Audiencia"] = "#2563eb",
        ["Fundado"] = "#15803d",
        ["Disolucion"] = "#c2410c",
        ["Registro"] = "#64748b",
    };

    private static readonly Dictionary<string, string> ColoresPersonal = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Recordatorio"] = "#7c3aed",
        ["Reunion"] = "#0891b2",
        ["Plazo"] = "#dc2626",
        ["Otro"] = "#475569",
    };

    private readonly ApplicationDbContext _db;

    public CalendarService(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<CalendarioEventoDto>> GetEventosAsync(
        int userId,
        bool esAdmin,
        int anio,
        int mes,
        CancellationToken ct = default)
    {
        var inicio = new DateTime(anio, mes, 1);
        var fin = inicio.AddMonths(1);

        var eventos = new List<CalendarioEventoDto>();

        var queryExp = _db.Expedientes
            .AsNoTracking()
            .Where(e => e.Activo);

        if (!esAdmin)
        {
            queryExp = queryExp.Where(e => e.IdUsuarioCreador == userId);
        }

        var expedientes = await queryExp
            .Select(e => new
            {
                e.IdExpediente,
                e.CodigoExpediente,
                e.FechaRegistro,
                e.FechaAudiencia,
                e.FechaFundado,
                e.FechaDisolucion,
            })
            .ToListAsync(ct);

        foreach (var e in expedientes)
        {
            AgregarSiEnRango(eventos, e.FechaRegistro, "Registro", $"Registro · {e.CodigoExpediente}",
                e.IdExpediente, e.CodigoExpediente, inicio, fin);

            if (e.FechaAudiencia.HasValue)
            {
                AgregarSiEnRango(eventos, e.FechaAudiencia.Value, "Audiencia", $"Audiencia · {e.CodigoExpediente}",
                    e.IdExpediente, e.CodigoExpediente, inicio, fin);
            }

            if (e.FechaFundado.HasValue)
            {
                AgregarSiEnRango(eventos, e.FechaFundado.Value, "Fundado", $"Fundado · {e.CodigoExpediente}",
                    e.IdExpediente, e.CodigoExpediente, inicio, fin);
            }

            if (e.FechaDisolucion.HasValue)
            {
                AgregarSiEnRango(eventos, e.FechaDisolucion.Value, "Disolucion", $"Disolución · {e.CodigoExpediente}",
                    e.IdExpediente, e.CodigoExpediente, inicio, fin);
            }
        }

        var personalQuery = _db.EventosCalendario
            .AsNoTracking()
            .Where(ev => ev.Activo && ev.FechaInicio >= inicio && ev.FechaInicio < fin);

        if (!esAdmin)
        {
            personalQuery = personalQuery.Where(ev => ev.IdUsuario == userId);
        }

        var personal = await personalQuery
            .Select(ev => new
            {
                ev.IdEvento,
                ev.Titulo,
                ev.Descripcion,
                ev.FechaInicio,
                ev.Tipo,
                ev.Color,
                ev.IdExpediente,
                Codigo = ev.Expediente != null ? ev.Expediente.CodigoExpediente : null,
            })
            .ToListAsync(ct);

        foreach (var ev in personal)
        {
            eventos.Add(new CalendarioEventoDto
            {
                Id = $"ev-{ev.IdEvento}",
                Fecha = ev.FechaInicio,
                Titulo = ev.Titulo,
                Descripcion = ev.Descripcion,
                Tipo = ev.Tipo,
                Color = ResolverColorPersonal(ev.Color, ev.Tipo),
                IdExpediente = ev.IdExpediente,
                CodigoExpediente = ev.Codigo,
                EsPersonal = true,
                IdEvento = ev.IdEvento,
            });
        }

        return eventos
            .OrderBy(e => e.Fecha)
            .ThenBy(e => e.Titulo)
            .ToList();
    }

    public async Task<int> CrearEventoAsync(int userId, CrearEventoCalendarioViewModel model, CancellationToken ct = default)
    {
        if (!model.Fecha.HasValue)
        {
            throw new ArgumentException("La fecha es obligatoria.");
        }

        if (model.IdExpediente.HasValue)
        {
            var existe = await _db.Expedientes
                .AnyAsync(e => e.IdExpediente == model.IdExpediente.Value && e.Activo, ct);
            if (!existe)
            {
                throw new InvalidOperationException("El expediente indicado no existe.");
            }
        }

        var fecha = model.Fecha.Value.Date;
        if (model.Hora.HasValue)
        {
            fecha = fecha.Add(model.Hora.Value);
        }

        var tipo = string.IsNullOrWhiteSpace(model.Tipo) ? "Recordatorio" : model.Tipo.Trim();

        var entity = new EventoCalendario
        {
            IdUsuario = userId,
            IdExpediente = model.IdExpediente,
            Titulo = model.Titulo.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(model.Descripcion) ? null : model.Descripcion.Trim(),
            FechaInicio = fecha,
            Tipo = tipo,
            Color = ResolverColorPersonal(model.Color, tipo),
            Activo = true,
        };

        _db.EventosCalendario.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity.IdEvento;
    }

    public async Task<bool> EliminarEventoAsync(int userId, int idEvento, bool esAdmin, CancellationToken ct = default)
    {
        var ev = await _db.EventosCalendario.FirstOrDefaultAsync(e => e.IdEvento == idEvento && e.Activo, ct);
        if (ev == null) return false;

        if (!esAdmin && ev.IdUsuario != userId) return false;

        ev.Activo = false;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EventoCalendario?> GetEventoAsync(int userId, int idEvento, bool esAdmin, CancellationToken ct = default)
    {
        var ev = await _db.EventosCalendario
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdEvento == idEvento && e.Activo, ct);

        if (ev == null) return null;
        if (!esAdmin && ev.IdUsuario != userId) return null;
        return ev;
    }

    public async Task<bool> ActualizarEventoAsync(
        int userId,
        EditarEventoCalendarioViewModel model,
        bool esAdmin,
        CancellationToken ct = default)
    {
        var ev = await _db.EventosCalendario.FirstOrDefaultAsync(e => e.IdEvento == model.IdEvento && e.Activo, ct);
        if (ev == null) return false;
        if (!esAdmin && ev.IdUsuario != userId) return false;

        if (!model.Fecha.HasValue)
        {
            throw new ArgumentException("La fecha es obligatoria.");
        }

        if (model.IdExpediente.HasValue)
        {
            var existe = await _db.Expedientes
                .AnyAsync(e => e.IdExpediente == model.IdExpediente.Value && e.Activo, ct);
            if (!existe)
            {
                throw new InvalidOperationException("El expediente indicado no existe.");
            }
        }

        var fecha = model.Fecha.Value.Date;
        if (model.Hora.HasValue)
        {
            fecha = fecha.Add(model.Hora.Value);
        }

        var tipo = string.IsNullOrWhiteSpace(model.Tipo) ? "Recordatorio" : model.Tipo.Trim();

        ev.Titulo = model.Titulo.Trim();
        ev.Descripcion = string.IsNullOrWhiteSpace(model.Descripcion) ? null : model.Descripcion.Trim();
        ev.FechaInicio = fecha;
        ev.Tipo = tipo;
        ev.Color = ResolverColorPersonal(model.Color, tipo);
        ev.IdExpediente = model.IdExpediente;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    private static string ResolverColorPersonal(string? color, string tipo)
    {
        if (!string.IsNullOrWhiteSpace(color) &&
            System.Text.RegularExpressions.Regex.IsMatch(color.Trim(), @"^#[0-9A-Fa-f]{6}$"))
        {
            return color.Trim();
        }

        return ColoresPersonal.GetValueOrDefault(tipo, ColoresPersonal["Otro"]);
    }

    private static void AgregarSiEnRango(
        List<CalendarioEventoDto> lista,
        DateTime fecha,
        string tipo,
        string titulo,
        int idExpediente,
        string codigo,
        DateTime inicio,
        DateTime fin)
    {
        if (fecha < inicio || fecha >= fin) return;

        lista.Add(new CalendarioEventoDto
        {
            Id = $"exp-{idExpediente}-{tipo}",
            Fecha = fecha,
            Titulo = titulo,
            Tipo = tipo,
            Color = ColoresExpediente.GetValueOrDefault(tipo, "#2563eb"),
            IdExpediente = idExpediente,
            CodigoExpediente = codigo,
            EsPersonal = false,
        });
    }
}
