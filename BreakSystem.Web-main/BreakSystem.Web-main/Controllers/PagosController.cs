using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

/// <summary>
/// Módulo de Registro de Pagos: vista transversal de todos los pagos de los
/// expedientes con filtros, indicadores, exportación CSV y asistente de IA.
/// Un usuario no administrador solo ve y gestiona pagos de sus propios expedientes.
/// </summary>
[Authorize]
public class PagosController : Controller
{
    private const int DefaultPageSize = 15;

    private readonly ApplicationDbContext _context;
    private readonly IAuditService _audit;
    private readonly IPagoInsightService _insights;

    public PagosController(ApplicationDbContext context, IAuditService audit, IPagoInsightService insights)
    {
        _context = context;
        _audit = audit;
        _insights = insights;
    }

    // ─────────────────────────────── Listado ────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Index(
        string? q = null,
        int? tipoPagoId = null,
        DateTime? desde = null,
        DateTime? hasta = null,
        string estado = "activos",
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var esAdmin = User.IsAdministrador();
        var query = BuildVisibleQuery(userId, esAdmin);

        // Filtro por estado del registro.
        query = estado switch
        {
            "anulados" => query.Where(p => !p.Activo),
            "todos" => query,
            _ => query.Where(p => p.Activo),
        };

        if (tipoPagoId.HasValue && tipoPagoId.Value > 0)
        {
            query = query.Where(p => p.IdTipoPago == tipoPagoId.Value);
        }

        if (desde.HasValue)
        {
            query = query.Where(p => p.FechaPago >= desde.Value.Date);
        }

        if (hasta.HasValue)
        {
            var hastaFin = hasta.Value.Date.AddDays(1);
            query = query.Where(p => p.FechaPago < hastaFin);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p =>
                p.CodigoVoucher.Contains(term) ||
                p.IdExpedienteNavigation.CodigoExpediente.Contains(term));
        }

        var proyectado = query
            .OrderByDescending(p => p.FechaPago)
            .ThenByDescending(p => p.IdPago)
            .Select(p => new PagoListItemDto
            {
                IdPago = p.IdPago,
                IdExpediente = p.IdExpediente,
                CodigoExpediente = p.IdExpedienteNavigation.CodigoExpediente,
                TipoPagoNombre = p.IdTipoPagoNavigation.Nombre,
                Monto = p.Monto,
                CodigoVoucher = p.CodigoVoucher,
                FechaPago = p.FechaPago,
                Activo = p.Activo,
                ExpedienteEstado = p.IdExpedienteNavigation.IdEstadoNavigation.NombreEstado,
                PuedeGestionar = esAdmin || p.IdExpedienteNavigation.IdUsuarioCreador == userId,
            });

        var vm = new PagosIndexViewModel
        {
            Pagos = await PagedList<PagoListItemDto>.CreateAsync(proyectado, page, pageSize, ct),
            Busqueda = q,
            TipoPagoId = tipoPagoId,
            Desde = desde,
            Hasta = hasta,
            Estado = estado,
            Resumen = await BuildResumenAsync(userId, esAdmin, ct),
            TiposPagoFiltro = await GetTiposPagoSelectAsync(tipoPagoId, ct),
            Insights = await _insights.GenerateAsync(userId, esAdmin, ct),
        };

        return View(vm);
    }

    // ─────────────────────────────── Registrar ──────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Create(int? idExpediente = null, CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        await PopulateCreateCatalogsAsync(userId, User.IsAdministrador(), idExpediente, null, ct);
        return View(new CrearPagoViewModel
        {
            IdExpediente = idExpediente ?? 0,
            FechaPago = DateTime.Today,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CrearPagoViewModel model, CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var esAdmin = User.IsAdministrador();

        if (!ModelState.IsValid)
        {
            await PopulateCreateCatalogsAsync(userId, esAdmin, model.IdExpediente, model.IdTipoPago, ct);
            return View(model);
        }

        var expediente = await _context.Expedientes
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == model.IdExpediente && e.Activo, ct);

        if (expediente == null)
        {
            ModelState.AddModelError(nameof(model.IdExpediente), "El expediente seleccionado no existe o está inactivo.");
            await PopulateCreateCatalogsAsync(userId, esAdmin, model.IdExpediente, model.IdTipoPago, ct);
            return View(model);
        }

        if (!esAdmin && expediente.IdUsuarioCreador != userId)
        {
            return Forbid();
        }

        var tipoExiste = await _context.TiposPagos.AnyAsync(t => t.IdTipoPago == model.IdTipoPago, ct);
        if (!tipoExiste)
        {
            ModelState.AddModelError(nameof(model.IdTipoPago), "El tipo de pago no es válido.");
            await PopulateCreateCatalogsAsync(userId, esAdmin, model.IdExpediente, model.IdTipoPago, ct);
            return View(model);
        }

        // La BD exige unicidad por (expediente, tipo) incluso para registros anulados.
        var yaExiste = await _context.Pagos.AnyAsync(
            p => p.IdExpediente == model.IdExpediente && p.IdTipoPago == model.IdTipoPago, ct);
        if (yaExiste)
        {
            ModelState.AddModelError(nameof(model.IdTipoPago),
                "Ese expediente ya tiene un pago de este tipo (activo o anulado). Edítelo o reactívelo desde el listado.");
            await PopulateCreateCatalogsAsync(userId, esAdmin, model.IdExpediente, model.IdTipoPago, ct);
            return View(model);
        }

        var voucher = model.CodigoVoucher.Trim();
        var voucherRepetido = await _context.Pagos.AnyAsync(p => p.Activo && p.CodigoVoucher == voucher, ct);
        if (voucherRepetido)
        {
            ModelState.AddModelError(nameof(model.CodigoVoucher),
                "Ese código de voucher ya figura en otro pago activo. Verifique el comprobante.");
            await PopulateCreateCatalogsAsync(userId, esAdmin, model.IdExpediente, model.IdTipoPago, ct);
            return View(model);
        }

        var fecha = model.FechaPago?.Date ?? DateTime.Today;
        var pago = new Pago
        {
            IdExpediente = model.IdExpediente,
            IdTipoPago = model.IdTipoPago,
            Monto = decimal.Round(model.Monto, 2, MidpointRounding.AwayFromZero),
            CodigoVoucher = voucher,
            // Si el pago es de hoy conservamos la hora real; si es retroactivo, la fecha del comprobante.
            FechaPago = fecha == DateTime.Today ? DateTime.Now : fecha,
            Activo = true,
        };

        _context.Pagos.Add(pago);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "No se pudo guardar el pago (posible duplicado por tipo).");
            await PopulateCreateCatalogsAsync(userId, esAdmin, model.IdExpediente, model.IdTipoPago, ct);
            return View(model);
        }

        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Pago registrado desde módulo Pagos (voucher {pago.CodigoVoucher}, S/ {pago.Monto:0.##})", ct);

        TempData["PagosOk"] = $"Pago de S/ {pago.Monto:N2} registrado en el expediente {expediente.CodigoExpediente}.";
        return RedirectToAction(nameof(Index));
    }

    // ─────────────────────────────── Editar ─────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var (pago, error) = await GetPagoAutorizadoAsync(id, ct);
        if (error != null)
        {
            return error;
        }

        var vm = new EditarPagoViewModel
        {
            IdPago = pago!.IdPago,
            CodigoExpediente = pago.IdExpedienteNavigation.CodigoExpediente,
            TipoPagoNombre = pago.IdTipoPagoNavigation.Nombre,
            Activo = pago.Activo,
            Monto = pago.Monto,
            CodigoVoucher = pago.CodigoVoucher,
            FechaPago = pago.FechaPago.Date,
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditarPagoViewModel model, CancellationToken ct = default)
    {
        var (pago, error) = await GetPagoAutorizadoAsync(model.IdPago, ct);
        if (error != null)
        {
            return error;
        }

        if (!ModelState.IsValid)
        {
            model.CodigoExpediente = pago!.IdExpedienteNavigation.CodigoExpediente;
            model.TipoPagoNombre = pago.IdTipoPagoNavigation.Nombre;
            model.Activo = pago.Activo;
            return View(model);
        }

        var voucher = model.CodigoVoucher.Trim();
        var voucherRepetido = await _context.Pagos.AnyAsync(
            p => p.Activo && p.CodigoVoucher == voucher && p.IdPago != model.IdPago, ct);
        if (voucherRepetido)
        {
            ModelState.AddModelError(nameof(model.CodigoVoucher),
                "Ese código de voucher ya figura en otro pago activo.");
            model.CodigoExpediente = pago!.IdExpedienteNavigation.CodigoExpediente;
            model.TipoPagoNombre = pago.IdTipoPagoNavigation.Nombre;
            model.Activo = pago.Activo;
            return View(model);
        }

        pago!.Monto = decimal.Round(model.Monto, 2, MidpointRounding.AwayFromZero);
        pago.CodigoVoucher = voucher;
        pago.FechaPago = model.FechaPago.Date == pago.FechaPago.Date ? pago.FechaPago : model.FechaPago.Date;

        await _context.SaveChangesAsync(ct);
        await _audit.LogAsync(CurrentUser.GetIdOrZero(User), pago.IdExpediente,
            $"Pago actualizado (ID {pago.IdPago}, voucher {pago.CodigoVoucher}, S/ {pago.Monto:0.##})", ct);

        TempData["PagosOk"] = "Pago actualizado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // ───────────────────────── Anular / Reactivar ───────────────────────────

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Anular(int id, CancellationToken ct = default)
    {
        var (pago, error) = await GetPagoAutorizadoAsync(id, ct);
        if (error != null)
        {
            return error;
        }

        if (pago!.Activo)
        {
            pago.Activo = false;
            await _context.SaveChangesAsync(ct);
            await _audit.LogAsync(CurrentUser.GetIdOrZero(User), pago.IdExpediente,
                $"Pago anulado (ID {pago.IdPago}, voucher {pago.CodigoVoucher})", ct);
        }

        TempData["PagosOk"] = "Pago anulado. Puede reactivarlo desde el filtro de anulados.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reactivar(int id, CancellationToken ct = default)
    {
        var (pago, error) = await GetPagoAutorizadoAsync(id, ct);
        if (error != null)
        {
            return error;
        }

        if (!pago!.Activo)
        {
            pago.Activo = true;
            await _context.SaveChangesAsync(ct);
            await _audit.LogAsync(CurrentUser.GetIdOrZero(User), pago.IdExpediente,
                $"Pago reactivado (ID {pago.IdPago}, voucher {pago.CodigoVoucher})", ct);
        }

        TempData["PagosOk"] = "Pago reactivado correctamente.";
        return RedirectToAction(nameof(Index), new { estado = "anulados" });
    }

    // ─────────────────────────────── Exportar ───────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Export(
        string? q = null,
        int? tipoPagoId = null,
        DateTime? desde = null,
        DateTime? hasta = null,
        string estado = "activos",
        CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var query = BuildVisibleQuery(userId, User.IsAdministrador());

        query = estado switch
        {
            "anulados" => query.Where(p => !p.Activo),
            "todos" => query,
            _ => query.Where(p => p.Activo),
        };

        if (tipoPagoId.HasValue && tipoPagoId.Value > 0)
        {
            query = query.Where(p => p.IdTipoPago == tipoPagoId.Value);
        }

        if (desde.HasValue)
        {
            query = query.Where(p => p.FechaPago >= desde.Value.Date);
        }

        if (hasta.HasValue)
        {
            var hastaFin = hasta.Value.Date.AddDays(1);
            query = query.Where(p => p.FechaPago < hastaFin);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p =>
                p.CodigoVoucher.Contains(term) ||
                p.IdExpedienteNavigation.CodigoExpediente.Contains(term));
        }

        var pagos = await query
            .OrderByDescending(p => p.FechaPago)
            .Select(p => new
            {
                p.IdExpedienteNavigation.CodigoExpediente,
                Tipo = p.IdTipoPagoNavigation.Nombre,
                p.Monto,
                p.CodigoVoucher,
                p.FechaPago,
                p.Activo,
            })
            .ToListAsync(ct);

        var rows = new List<IReadOnlyList<string?>>
        {
            new[] { "Expediente", "Tipo de pago", "Monto (S/)", "Voucher", "Fecha de pago", "Estado" }
        };

        rows.AddRange(pagos.Select(p => (IReadOnlyList<string?>)new[]
        {
            p.CodigoExpediente,
            p.Tipo,
            p.Monto.ToString("0.00"),
            p.CodigoVoucher,
            p.FechaPago.ToString("yyyy-MM-dd HH:mm"),
            p.Activo ? "Activo" : "Anulado",
        }));

        var bytes = Services.Reportes.CsvWriter.ToCsvBytes(rows);
        return File(bytes, "text/csv", $"pagos-{DateTime.Now:yyyyMMdd-HHmm}.csv");
    }

    // ─────────────────────────── Asistente IA ───────────────────────────────

    /// <summary>Genera el análisis inteligente del módulo de pagos (consumido vía fetch).</summary>
    [HttpGet]
    public async Task<IActionResult> Insights(CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var dto = await _insights.GenerateAsync(userId, User.IsAdministrador(), ct);
        return Json(dto);
    }

    // ─────────────────────────────── Helpers ────────────────────────────────

    private IQueryable<Pago> BuildVisibleQuery(int userId, bool esAdmin)
    {
        var query = _context.Pagos.AsNoTracking().AsQueryable();
        if (!esAdmin)
        {
            query = query.Where(p => p.IdExpedienteNavigation.IdUsuarioCreador == userId);
        }

        return query;
    }

    private async Task<PagosResumenDto> BuildResumenAsync(int userId, bool esAdmin, CancellationToken ct)
    {
        var activos = BuildVisibleQuery(userId, esAdmin).Where(p => p.Activo);

        var inicioMes = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var inicioSiguiente = inicioMes.AddMonths(1);

        var totales = await activos
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Sum(p => p.Monto),
                Cantidad = g.Count(),
                MontoMes = g.Where(p => p.FechaPago >= inicioMes && p.FechaPago < inicioSiguiente).Sum(p => (decimal?)p.Monto) ?? 0m,
                PagosMes = g.Count(p => p.FechaPago >= inicioMes && p.FechaPago < inicioSiguiente),
            })
            .FirstOrDefaultAsync(ct);

        var expedientes = _context.Expedientes.AsNoTracking().Where(e => e.Activo);
        if (!esAdmin)
        {
            expedientes = expedientes.Where(e => e.IdUsuarioCreador == userId);
        }

        var sinPago = await expedientes.CountAsync(e => !e.Pagos.Any(p => p.Activo), ct);

        return new PagosResumenDto
        {
            TotalRecaudado = totales?.Total ?? 0m,
            TotalPagos = totales?.Cantidad ?? 0,
            MontoMesActual = totales?.MontoMes ?? 0m,
            PagosMesActual = totales?.PagosMes ?? 0,
            TicketPromedio = totales is { Cantidad: > 0 } ? totales.Total / totales.Cantidad : 0m,
            ExpedientesSinPago = sinPago,
        };
    }

    private async Task<List<SelectListItem>> GetTiposPagoSelectAsync(int? seleccionado, CancellationToken ct)
    {
        return await _context.TiposPagos
            .AsNoTracking()
            .OrderBy(t => t.Nombre)
            .Select(t => new SelectListItem
            {
                Value = t.IdTipoPago.ToString(),
                Text = t.Nombre,
                Selected = seleccionado.HasValue && t.IdTipoPago == seleccionado.Value,
            })
            .ToListAsync(ct);
    }

    private async Task PopulateCreateCatalogsAsync(
        int userId, bool esAdmin, int? idExpediente, int? idTipoPago, CancellationToken ct)
    {
        var expedientes = _context.Expedientes.AsNoTracking().Where(e => e.Activo);
        if (!esAdmin)
        {
            expedientes = expedientes.Where(e => e.IdUsuarioCreador == userId);
        }

        var items = await expedientes
            .OrderByDescending(e => e.FechaRegistro)
            .Select(e => new { e.IdExpediente, e.CodigoExpediente })
            .Take(300)
            .ToListAsync(ct);

        ViewBag.ExpedientesSelect = new SelectList(items, "IdExpediente", "CodigoExpediente", idExpediente);
        ViewBag.TiposPagoSelect = new SelectList(
            await _context.TiposPagos.AsNoTracking().OrderBy(t => t.Nombre).ToListAsync(ct),
            "IdTipoPago", "Nombre", idTipoPago);
    }

    /// <summary>
    /// Carga el pago con sus relaciones y valida la autorización del usuario actual.
    /// Devuelve el error HTTP correspondiente cuando no existe o no le pertenece.
    /// </summary>
    private async Task<(Pago? Pago, IActionResult? Error)> GetPagoAutorizadoAsync(int idPago, CancellationToken ct)
    {
        var pago = await _context.Pagos
            .Include(p => p.IdExpedienteNavigation)
            .Include(p => p.IdTipoPagoNavigation)
            .FirstOrDefaultAsync(p => p.IdPago == idPago, ct);

        if (pago == null)
        {
            return (null, NotFound());
        }

        var userId = CurrentUser.GetIdOrZero(User);
        if (!User.IsAdministrador() && pago.IdExpedienteNavigation.IdUsuarioCreador != userId)
        {
            return (null, Forbid());
        }

        return (pago, null);
    }
}
