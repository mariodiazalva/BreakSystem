using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.SoloAdmin)]
public class CatalogosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditService _audit;

    public CatalogosController(ApplicationDbContext context, IAuditService audit)
    {
        _context = context;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string tab = "estados", CancellationToken ct = default)
    {
        tab = NormalizeTab(tab);
        var vm = new CatalogosIndexViewModel
        {
            Tab = tab,
            Estados = await _context.EstadosExpedientes.AsNoTracking().OrderBy(e => e.OrdenProceso).ToListAsync(ct),
            TiposDocumento = await _context.TiposDocumentos.AsNoTracking().OrderBy(t => t.Nombre).ToListAsync(ct),
            TiposPago = await _context.TiposPagos.AsNoTracking().OrderBy(t => t.Nombre).ToListAsync(ct),
            TiposExpediente = await _context.TiposExpediente.AsNoTracking().OrderBy(t => t.Nombre).ToListAsync(ct),
        };
        return View(vm);
    }

    // ─── Estados ───────────────────────────────────────────────────────────────

    [HttpGet]
    public IActionResult CrearEstado() => View(new CatalogoEstadoViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearEstado(CatalogoEstadoViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        _context.EstadosExpedientes.Add(new EstadosExpediente
        {
            NombreEstado = model.NombreEstado.Trim(),
            OrdenProceso = model.OrdenProceso,
            Activo = model.Activo,
        });
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Estado creado", model.NombreEstado, ct);
        TempData["CatalogoMsg"] = "Estado registrado.";
        return RedirectToAction(nameof(Index), new { tab = "estados" });
    }

    [HttpGet]
    public async Task<IActionResult> EditarEstado(int id, CancellationToken ct)
    {
        var item = await _context.EstadosExpedientes.FindAsync([id], ct);
        if (item is null) return NotFound();
        return View("CrearEstado", new CatalogoEstadoViewModel
        {
            IdEstado = item.IdEstado,
            NombreEstado = item.NombreEstado,
            OrdenProceso = item.OrdenProceso,
            Activo = item.Activo,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarEstado(CatalogoEstadoViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var item = await _context.EstadosExpedientes.FindAsync([model.IdEstado], ct);
        if (item is null) return NotFound();

        item.NombreEstado = model.NombreEstado.Trim();
        item.OrdenProceso = model.OrdenProceso;
        item.Activo = model.Activo;
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Estado actualizado", model.NombreEstado, ct);
        TempData["CatalogoMsg"] = "Estado actualizado.";
        return RedirectToAction(nameof(Index), new { tab = "estados" });
    }

    // ─── Tipos documento ─────────────────────────────────────────────────────

    [HttpGet]
    public IActionResult CrearTipoDocumento() => View(new CatalogoTipoDocumentoViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearTipoDocumento(CatalogoTipoDocumentoViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        _context.TiposDocumentos.Add(new TiposDocumento
        {
            Nombre = model.Nombre.Trim(),
            EsObligatorio = model.EsObligatorio,
            Activo = model.Activo,
        });
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Tipo documento creado", model.Nombre, ct);
        TempData["CatalogoMsg"] = "Tipo de documento registrado.";
        return RedirectToAction(nameof(Index), new { tab = "documentos" });
    }

    [HttpGet]
    public async Task<IActionResult> EditarTipoDocumento(int id, CancellationToken ct)
    {
        var item = await _context.TiposDocumentos.FindAsync([id], ct);
        if (item is null) return NotFound();
        return View("CrearTipoDocumento", new CatalogoTipoDocumentoViewModel
        {
            IdTipoDocumento = item.IdTipoDocumento,
            Nombre = item.Nombre,
            EsObligatorio = item.EsObligatorio,
            Activo = item.Activo,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarTipoDocumento(CatalogoTipoDocumentoViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var item = await _context.TiposDocumentos.FindAsync([model.IdTipoDocumento], ct);
        if (item is null) return NotFound();

        item.Nombre = model.Nombre.Trim();
        item.EsObligatorio = model.EsObligatorio;
        item.Activo = model.Activo;
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Tipo documento actualizado", model.Nombre, ct);
        TempData["CatalogoMsg"] = "Tipo de documento actualizado.";
        return RedirectToAction(nameof(Index), new { tab = "documentos" });
    }

    // ─── Tipos pago ────────────────────────────────────────────────────────────

    [HttpGet]
    public IActionResult CrearTipoPago() => View(new CatalogoTipoPagoViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearTipoPago(CatalogoTipoPagoViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        _context.TiposPagos.Add(new TiposPago
        {
            Nombre = model.Nombre.Trim(),
            EsUnicoPorExpediente = model.EsUnicoPorExpediente,
        });
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Tipo pago creado", model.Nombre, ct);
        TempData["CatalogoMsg"] = "Tipo de pago registrado.";
        return RedirectToAction(nameof(Index), new { tab = "pagos" });
    }

    [HttpGet]
    public async Task<IActionResult> EditarTipoPago(int id, CancellationToken ct)
    {
        var item = await _context.TiposPagos.FindAsync([id], ct);
        if (item is null) return NotFound();
        return View("CrearTipoPago", new CatalogoTipoPagoViewModel
        {
            IdTipoPago = item.IdTipoPago,
            Nombre = item.Nombre,
            EsUnicoPorExpediente = item.EsUnicoPorExpediente,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarTipoPago(CatalogoTipoPagoViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var item = await _context.TiposPagos.FindAsync([model.IdTipoPago], ct);
        if (item is null) return NotFound();

        item.Nombre = model.Nombre.Trim();
        item.EsUnicoPorExpediente = model.EsUnicoPorExpediente;
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Tipo pago actualizado", model.Nombre, ct);
        TempData["CatalogoMsg"] = "Tipo de pago actualizado.";
        return RedirectToAction(nameof(Index), new { tab = "pagos" });
    }

    // ─── Tipos expediente ────────────────────────────────────────────────────

    [HttpGet]
    public IActionResult CrearTipoExpediente() => View(new CatalogoTipoExpedienteViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearTipoExpediente(CatalogoTipoExpedienteViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        _context.TiposExpediente.Add(new TipoExpediente
        {
            Nombre = model.Nombre.Trim(),
            Activo = model.Activo,
        });
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Tipo expediente creado", model.Nombre, ct);
        TempData["CatalogoMsg"] = "Tipo de expediente registrado.";
        return RedirectToAction(nameof(Index), new { tab = "expedientes" });
    }

    [HttpGet]
    public async Task<IActionResult> EditarTipoExpediente(int id, CancellationToken ct)
    {
        var item = await _context.TiposExpediente.FindAsync([id], ct);
        if (item is null) return NotFound();
        return View("CrearTipoExpediente", new CatalogoTipoExpedienteViewModel
        {
            IdTipoExpediente = item.IdTipoExpediente,
            Nombre = item.Nombre,
            Activo = item.Activo,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarTipoExpediente(CatalogoTipoExpedienteViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var item = await _context.TiposExpediente.FindAsync([model.IdTipoExpediente], ct);
        if (item is null) return NotFound();

        item.Nombre = model.Nombre.Trim();
        item.Activo = model.Activo;
        await _context.SaveChangesAsync(ct);
        await LogCatalogoAsync("Tipo expediente actualizado", model.Nombre, ct);
        TempData["CatalogoMsg"] = "Tipo de expediente actualizado.";
        return RedirectToAction(nameof(Index), new { tab = "expedientes" });
    }

    private async Task LogCatalogoAsync(string accion, string nombre, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrNull(User);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.LogSystemAsync(userId, "Catálogos", accion, nombre, ipAddress: ip, ct: ct);
    }

    private static string NormalizeTab(string tab) => tab switch
    {
        "documentos" or "pagos" or "expedientes" or "estados" => tab,
        _ => "estados",
    };
}
