using BreakSystem.Web.Authorization;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BreakSystem.Web.Data;

namespace BreakSystem.Web.Controllers;

[Authorize]
public class CalendarioController : Controller
{
    private readonly ICalendarService _calendar;
    private readonly ApplicationDbContext _context;

    public CalendarioController(ICalendarService calendar, ApplicationDbContext context)
    {
        _calendar = calendar;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? anio, int? mes, CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var hoy = DateTime.Today;
        var y = anio ?? hoy.Year;
        var m = mes ?? hoy.Month;

        if (m < 1) { m = 12; y--; }
        if (m > 12) { m = 1; y++; }

        var esAdmin = User.IsAdministrador();
        var eventos = await _calendar.GetEventosAsync(userId, esAdmin, y, m, ct);

        await PopulateExpedientesSelect(userId, esAdmin, ct);

        var vm = new CalendarioViewModel
        {
            Anio = y,
            Mes = m,
            MesNombre = System.Globalization.CultureInfo.GetCultureInfo("es-ES").TextInfo.ToTitleCase(
                new DateTime(y, m, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("es-ES"))),
            Eventos = eventos,
            NuevoEvento = new CrearEventoCalendarioViewModel { Fecha = hoy },
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearEvento(
        [Bind(Prefix = "NuevoEvento")] CrearEventoCalendarioViewModel model,
        int anio,
        int mes,
        CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            TempData["CalendarioMsg"] = "Revise los datos del evento.";
            return RedirectToAction(nameof(Index), new { anio, mes });
        }

        try
        {
            await _calendar.CrearEventoAsync(userId, model, ct);
            TempData["CalendarioMsg"] = "Evento agregado al calendario.";
        }
        catch (Exception)
        {
            TempData["CalendarioMsg"] = "No se pudo guardar el evento.";
        }

        var fechaRedirect = model.Fecha?.Year ?? anio;
        var mesRedirect = model.Fecha?.Month ?? mes;
        return RedirectToAction(nameof(Index), new { anio = fechaRedirect, mes = mesRedirect });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarEvento(int idEvento, int anio, int mes, CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var ok = await _calendar.EliminarEventoAsync(userId, idEvento, User.IsAdministrador(), ct);
        TempData["CalendarioMsg"] = ok ? "Evento eliminado." : "No se pudo eliminar el evento.";
        return RedirectToAction(nameof(Index), new { anio, mes });
    }

    [HttpGet]
    public async Task<IActionResult> EditarEvento(int id, int anio, int mes, CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var ev = await _calendar.GetEventoAsync(userId, id, User.IsAdministrador(), ct);
        if (ev is null)
        {
            TempData["CalendarioMsg"] = "Evento no encontrado.";
            return RedirectToAction(nameof(Index), new { anio, mes });
        }

        ViewBag.Anio = anio;
        ViewBag.Mes = mes;
        await PopulateExpedientesSelect(userId, User.IsAdministrador(), ct);

        return View(new EditarEventoCalendarioViewModel
        {
            IdEvento = ev.IdEvento,
            Titulo = ev.Titulo,
            Descripcion = ev.Descripcion,
            Fecha = ev.FechaInicio.Date,
            Hora = ev.FechaInicio.TimeOfDay != TimeSpan.Zero ? ev.FechaInicio.TimeOfDay : null,
            Tipo = ev.Tipo,
            Color = ev.Color ?? "#7c3aed",
            IdExpediente = ev.IdExpediente,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarEvento(
        EditarEventoCalendarioViewModel model,
        int anio,
        int mes,
        CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Anio = anio;
            ViewBag.Mes = mes;
            await PopulateExpedientesSelect(userId, User.IsAdministrador(), ct);
            return View(model);
        }

        var ok = await _calendar.ActualizarEventoAsync(userId, model, User.IsAdministrador(), ct);
        TempData["CalendarioMsg"] = ok ? "Evento actualizado." : "No se pudo actualizar el evento.";
        return RedirectToAction(nameof(Index), new { anio, mes });
    }

    private async Task PopulateExpedientesSelect(int userId, bool esAdmin, CancellationToken ct)
    {
        var query = _context.Expedientes
            .AsNoTracking()
            .Where(e => e.Activo);

        if (!esAdmin)
        {
            query = query.Where(e => e.IdUsuarioCreador == userId);
        }

        var items = await query
            .OrderByDescending(e => e.FechaRegistro)
            .Select(e => new { e.IdExpediente, e.CodigoExpediente })
            .Take(200)
            .ToListAsync(ct);

        ViewBag.ExpedientesSelect = new SelectList(items, "IdExpediente", "CodigoExpediente");
    }
}
