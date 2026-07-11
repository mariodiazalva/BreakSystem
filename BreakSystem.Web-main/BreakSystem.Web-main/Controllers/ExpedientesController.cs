using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Expedientes;
using BreakSystem.Web.Services.Reportes;
using BreakSystem.Web.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize]
public class ExpedientesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IExpedienteQueryService _expedienteQuery;
    private readonly IExpedienteCatalogService _catalog;
    private readonly IExpedienteCommandService _commands;
    private readonly IExpedienteDetailService _detail;
    private readonly IAuditService _audit;
    private readonly IWebHostEnvironment _env;
    private readonly IExpedienteReportService _expedienteReport;
    private readonly IRequirementValidator _requirementValidator;

    public ExpedientesController(
        ApplicationDbContext context,
        IExpedienteQueryService expedienteQuery,
        IExpedienteCatalogService catalog,
        IExpedienteCommandService commands,
        IExpedienteDetailService detail,
        IAuditService audit,
        IWebHostEnvironment env,
        IExpedienteReportService expedienteReport,
        IRequirementValidator requirementValidator)
    {
        _context = context;
        _expedienteQuery = expedienteQuery;
        _catalog = catalog;
        _commands = commands;
        _detail = detail;
        _audit = audit;
        _env = env;
        _expedienteReport = expedienteReport;
        _requirementValidator = requirementValidator;
    }

    private const int DefaultPageSize = 15;

    private ExpedienteListFilter BuildListFilter(
        string? q = null,
        int? estadoId = null,
        int page = 1,
        int pageSize = DefaultPageSize) => new()
    {
        UserId = CurrentUser.GetIdOrZero(User),
        IsAdmin = User.IsAdministrador(),
        IsCliente = User.IsCliente(),
        Search = q,
        EstadoId = estadoId,
        Page = page,
        PageSize = pageSize,
    };

    private ExpedienteDetailRequest BuildDetailRequest(int idExpediente) => new()
    {
        IdExpediente = idExpediente,
        UserId = CurrentUser.GetIdOrZero(User),
        IsAdmin = User.IsAdministrador(),
        IsCliente = User.IsCliente(),
    };

    [HttpGet]
    public async Task<IActionResult> Index(string? q = null, int? estadoId = null, int page = 1, int pageSize = DefaultPageSize, CancellationToken ct = default)
    {
        var filter = BuildListFilter(q, estadoId, page, pageSize);

        var pagedItems = await _expedienteQuery.GetPagedAsync(filter, ct);

        ViewBag.EstadosFiltro = await _catalog.GetEstadosForSelectAsync(estadoId, ct);

        ViewBag.Busqueda = q;
        ViewBag.EstadoSeleccionado = estadoId;

        return View(pagedItems);
    }

    /// <summary>
    /// Exporta a CSV los expedientes que cumplen el mismo filtro de búsqueda/estado del listado.
    /// Respeta la autorización: un usuario no administrador solo exporta los suyos.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? q = null, int? estadoId = null, CancellationToken ct = default)
    {
        var filter = BuildListFilter(q, estadoId);

        var expedientes = await _expedienteQuery.GetForExportAsync(filter, ct);

        var rows = new List<IReadOnlyList<string?>>
        {
            new[] { "Código", "Tipo", "Estado", "Descripción", "Fecha registro", "Activo" }
        };

        rows.AddRange(expedientes.Select(e => (IReadOnlyList<string?>)new[]
        {
            e.CodigoExpediente,
            e.TipoExpediente?.Nombre,
            e.IdEstadoNavigation?.NombreEstado,
            e.Descripcion,
            e.FechaRegistro.ToString("yyyy-MM-dd HH:mm"),
            e.Activo ? "Sí" : "No",
        }));

        var bytes = Services.Reportes.CsvWriter.ToCsvBytes(rows);
        var fileName = $"expedientes-{DateTime.Now:yyyyMMdd-HHmm}.csv";
        return File(bytes, "text/csv", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(int id, CancellationToken ct = default)
    {
        var bytes = await _expedienteReport.BuildExpedientePdfAsync(
            id,
            CurrentUser.GetIdOrZero(User),
            User.IsAdministrador(),
            User.IsCliente(),
            ct);

        if (bytes is null)
        {
            return NotFound();
        }

        var codigo = await _context.Expedientes
            .AsNoTracking()
            .Where(e => e.IdExpediente == id)
            .Select(e => e.CodigoExpediente)
            .FirstOrDefaultAsync(ct);

        var fileName = $"expediente-{(codigo ?? id.ToString())}-{DateTime.Now:yyyyMMdd}.pdf";
        return File(bytes, "application/pdf", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var result = await _detail.GetDetailAsync(BuildDetailRequest(id), ct);

        if (result.Error == ExpedienteDetailError.NotFound) return NotFound();
        if (result.Error == ExpedienteDetailError.Forbidden) return Forbid();

        result.ViewModel!.ValidacionRequisitos = await _requirementValidator.ValidateExpedienteAsync(id, ct);

        ViewBag.TiposPagoSelect = new SelectList(result.TiposPagoSelect, "Value", "Text");
        return View(result.ViewModel);
    }

    [HttpPost]
    public async Task<IActionResult> AgregarConyuge(
        [Bind(Prefix = "FormConyuge")] AgregarConyugeViewModel model,
        CancellationToken ct)
    {
        if (model.IdExpediente <= 0)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            TempData["ExpedienteOk"] = "Revise los datos del cónyuge.";
            return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
        }

        var expediente = await _context.Expedientes.FirstOrDefaultAsync(e => e.IdExpediente == model.IdExpediente, ct);
        if (expediente == null)
        {
            return NotFound();
        }

        var userId = CurrentUser.GetIdOrZero(User);
        if (!User.IsAdministrador() && expediente.IdUsuarioCreador != userId)
        {
            return Forbid();
        }

        var dni = model.Dni.Trim();
        var dniTaken = await _context.Conyuges.AnyAsync(c => c.Dni == dni, ct);
        if (dniTaken)
        {
            TempData["ExpedienteOk"] = "Ese DNI ya figura en el sistema (incluso si el registro está inactivo). Use otro DNI o solicite reactivación al administrador.";
            return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
        }

        var entity = new Conyuge
        {
            IdExpediente = model.IdExpediente,
            Nombres = model.Nombres.Trim(),
            Dni = dni,
            FechaNacimiento = model.FechaNacimiento,
            Direccion = model.Direccion.Trim(),
            Correo = string.IsNullOrWhiteSpace(model.Correo) ? null : model.Correo.Trim(),
            Activo = true,
        };

        _context.Conyuges.Add(entity);
        await _context.SaveChangesAsync(ct);

        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Cónyuge agregado: {entity.Nombres} (DNI {entity.Dni})", ct);

        TempData["ExpedienteOk"] = "Cónyuge registrado en el expediente.";
        return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
    }

    [HttpPost]
    public async Task<IActionResult> EliminarConyuge(int idConyuge, int idExpediente, CancellationToken ct)
    {
        var expediente = await _context.Expedientes.FirstOrDefaultAsync(e => e.IdExpediente == idExpediente, ct);
        if (expediente == null)
        {
            return NotFound();
        }

        var userId = CurrentUser.GetIdOrZero(User);
        if (!User.IsAdministrador() && expediente.IdUsuarioCreador != userId)
        {
            return Forbid();
        }

        var conyuge = await _context.Conyuges.FirstOrDefaultAsync(c => c.IdConyuge == idConyuge && c.IdExpediente == idExpediente, ct);
        if (conyuge == null)
        {
            return NotFound();
        }

        conyuge.Activo = false;
        await _context.SaveChangesAsync(ct);

        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Cónyuge dado de baja (ID {conyuge.IdConyuge})", ct);

        TempData["ExpedienteOk"] = "Registro del cónyuge desactivado.";
        return RedirectToAction(nameof(Details), new { id = idExpediente });
    }

    [HttpPost]
    public async Task<IActionResult> RegistrarPago(
        [Bind(Prefix = "FormPago")] RegistrarPagoViewModel model,
        CancellationToken ct)
    {
        if (model.IdExpediente <= 0)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            TempData["ExpedienteOk"] = "Complete correctamente los datos del pago.";
            return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
        }

        var expediente = await _context.Expedientes.FirstOrDefaultAsync(e => e.IdExpediente == model.IdExpediente, ct);
        if (expediente == null)
        {
            return NotFound();
        }

        var userId = CurrentUser.GetIdOrZero(User);
        if (!User.IsAdministrador() && expediente.IdUsuarioCreador != userId)
        {
            return Forbid();
        }

        var tipoExists = await _context.TiposPagos.AnyAsync(t => t.IdTipoPago == model.IdTipoPago, ct);
        if (!tipoExists)
        {
            TempData["ExpedienteOk"] = "El tipo de pago no existe.";
            return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
        }

        var exists = await _context.Pagos.AnyAsync(
            p => p.IdExpediente == model.IdExpediente && p.IdTipoPago == model.IdTipoPago && p.Activo,
            ct);

        if (exists)
        {
            TempData["ExpedienteOk"] =
                "Ya existe un pago activo de ese tipo en este expediente. Elija otro tipo o revise los registros existentes.";
            return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
        }

        var pago = new Pago
        {
            IdExpediente = model.IdExpediente,
            IdTipoPago = model.IdTipoPago,
            Monto = decimal.Round(model.Monto, 2, MidpointRounding.AwayFromZero),
            CodigoVoucher = model.CodigoVoucher.Trim(),
            FechaPago = DateTime.Now,
            Activo = true,
        };

        _context.Pagos.Add(pago);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            TempData["ExpedienteOk"] = "No se pudo guardar el pago (posible duplicado por tipo).";
            return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
        }

        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Pago registrado (voucher {pago.CodigoVoucher}, S/ {pago.Monto:0.##})", ct);

        TempData["ExpedienteOk"] = "Pago registrado correctamente.";
        return RedirectToAction(nameof(Details), new { id = model.IdExpediente });
    }

    [HttpGet]
    [Authorize(Policy = Policies.PersonalInterno)]
    public async Task<IActionResult> Create(string? returnTo = null, CancellationToken ct = default)
    {
        ViewData["ReturnTo"] = returnTo;
        ViewBag.TiposExpediente = await _catalog.GetTiposForSelectAsync(ct: ct);
        var defaultEstadoId = await _catalog.GetDefaultEstadoIdAsync(ct);
        ViewBag.EstadosExpediente = await _catalog.GetEstadosForSelectAsync(defaultEstadoId, ct);
        return View(new CrearExpedienteViewModel { IdEstado = defaultEstadoId ?? 0 });
    }

    [HttpPost]
    [Authorize(Policy = Policies.PersonalInterno)]
    public async Task<IActionResult> Create(CrearExpedienteViewModel model, string? returnTo = null, CancellationToken ct = default)
    {
        ViewData["ReturnTo"] = returnTo;
        ViewBag.TiposExpediente = await _catalog.GetTiposForSelectAsync(model.IdTipoExpediente, ct);
        ViewBag.EstadosExpediente = await _catalog.GetEstadosForSelectAsync(model.IdEstado, ct);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var result = await _commands.CreateAsync(new CrearExpedienteCommand
        {
            UserId = userId,
            IdTipoExpediente = model.IdTipoExpediente,
            IdEstado = model.IdEstado,
            Descripcion = model.Descripcion,
        }, ct);

        if (result.Error == ExpedienteCommandError.InvalidEstado)
        {
            ModelState.AddModelError(nameof(CrearExpedienteViewModel.IdEstado), "El estado seleccionado no es válido.");
            return View(model);
        }

        if (result.Error == ExpedienteCommandError.InvalidTipo)
        {
            ModelState.AddModelError(nameof(CrearExpedienteViewModel.IdTipoExpediente), "El tipo de expediente no es válido.");
            return View(model);
        }

        var expediente = result.Entity!;
        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Expediente creado: {expediente.CodigoExpediente}", ct);

        TempData["ExpedienteOk"] = $"Expediente {expediente.CodigoExpediente} creado.";

        if (!string.IsNullOrWhiteSpace(returnTo) && Url.IsLocalUrl(returnTo))
        {
            return Redirect(returnTo);
        }

        return RedirectToAction("EnviarDocumento", "Documentos", new { idExpediente = expediente.IdExpediente });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var expediente = await _context.Expedientes
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == id, ct);

        if (expediente == null) return NotFound();
        if (!ExpedienteAccess.CanManage(expediente, userId, User.IsAdministrador(), User.IsCliente())) return Forbid();

        await PopulateCatalogAsync(expediente.IdTipoExpediente, expediente.IdEstado, ct);
        if (User.IsAdministrador())
        {
            await PopulateClientesSelectAsync(expediente.IdUsuarioCliente, ct);
        }

        var vm = new EditarExpedienteViewModel
        {
            IdExpediente = expediente.IdExpediente,
            CodigoExpediente = expediente.CodigoExpediente,
            IdTipoExpediente = expediente.IdTipoExpediente,
            Descripcion = expediente.Descripcion,
            IdEstado = expediente.IdEstado,
            FechaRegistro = expediente.FechaRegistro,
            IdUsuarioCliente = expediente.IdUsuarioCliente,
        };

        return View(vm);
    }

    [HttpPost]
    [Authorize(Policy = Policies.PersonalInterno)]
    public async Task<IActionResult> Edit(EditarExpedienteViewModel model, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var existing = await _context.Expedientes
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == model.IdExpediente, ct);

        await PopulateCatalogAsync(model.IdTipoExpediente, model.IdEstado, ct);
        if (User.IsAdministrador())
        {
            await PopulateClientesSelectAsync(model.IdUsuarioCliente, ct);
        }

        if (!ModelState.IsValid)
        {
            if (existing != null)
            {
                model.CodigoExpediente = existing.CodigoExpediente;
                model.FechaRegistro = existing.FechaRegistro;
            }
            return View(model);
        }

        var result = await _commands.UpdateAsync(new ActualizarExpedienteCommand
        {
            IdExpediente = model.IdExpediente,
            UserId = userId,
            IsAdmin = User.IsAdministrador(),
            IdTipoExpediente = model.IdTipoExpediente,
            IdEstado = model.IdEstado,
            Descripcion = model.Descripcion,
            IdUsuarioCliente = User.IsAdministrador() ? model.IdUsuarioCliente : null,
        }, ct);

        if (result.Error == ExpedienteCommandError.NotFound) return NotFound();
        if (result.Error == ExpedienteCommandError.Forbidden) return Forbid();
        if (result.Error == ExpedienteCommandError.InvalidEstado)
        {
            ModelState.AddModelError(nameof(EditarExpedienteViewModel.IdEstado), "El estado seleccionado no es válido.");
            model.CodigoExpediente = existing?.CodigoExpediente ?? model.CodigoExpediente;
            model.FechaRegistro = existing?.FechaRegistro ?? model.FechaRegistro;
            return View(model);
        }
        if (result.Error == ExpedienteCommandError.InvalidTipo)
        {
            ModelState.AddModelError(nameof(EditarExpedienteViewModel.IdTipoExpediente), "El tipo de expediente no es válido.");
            model.CodigoExpediente = existing?.CodigoExpediente ?? model.CodigoExpediente;
            model.FechaRegistro = existing?.FechaRegistro ?? model.FechaRegistro;
            return View(model);
        }

        var expediente = result.Entity!;
        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Expediente actualizado: {expediente.CodigoExpediente}", ct);

        TempData["ExpedienteOk"] = "Expediente actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstado(int id, int idEstado, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var expediente = await _context.Expedientes.FirstOrDefaultAsync(e => e.IdExpediente == id, ct);
        if (expediente == null) return NotFound();
        if (!User.IsAdministrador() && expediente.IdUsuarioCreador != userId) return Forbid();

        var estadoOk = await _catalog.IsEstadoValidoAsync(idEstado, ct);
        if (!estadoOk) return BadRequest();

        expediente.IdEstado = idEstado;
        await _context.SaveChangesAsync(ct);
        await _audit.LogAsync(userId, expediente.IdExpediente,
            $"Cambio de estado del expediente {expediente.CodigoExpediente}", ct);

        TempData["ExpedienteOk"] = "Estado actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id, CancellationToken ct)
    {
        if (id == null) return NotFound();

        var expediente = await _context.Expedientes
            .AsNoTracking()
            .Include(e => e.TipoExpediente)
            .Include(e => e.IdEstadoNavigation)
            .Include(e => e.IdUsuarioCreadorNavigation)
            .FirstOrDefaultAsync(e => e.IdExpediente == id, ct);

        if (expediente == null) return NotFound();

        ViewBag.DocumentosPendientesCount = await _context.DocumentosPendientesAprobacion
            .CountAsync(d => d.IdExpediente == id, ct);
        ViewBag.DocumentoVersionesCount = await _context.DocumentoVersiones.CountAsync(v => v.IdExpediente == id, ct);
        ViewBag.EventosCalendarioCount = await _context.EventosCalendario.CountAsync(ev => ev.IdExpediente == id, ct);
        ViewBag.ConyugesCount = await _context.Conyuges.CountAsync(c => c.IdExpediente == id, ct);
        ViewBag.PagosCount = await _context.Pagos.CountAsync(p => p.IdExpediente == id, ct);

        return View(expediente);
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var expediente = await _context.Expedientes.FirstOrDefaultAsync(e => e.IdExpediente == id, ct);
        if (expediente == null)
        {
            TempData["ExpedienteOk"] = "El expediente ya no existe.";
            return RedirectToAction(nameof(Index));
        }

        var codigo = expediente.CodigoExpediente;

        try
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(ct);
                try
                {
                    var versiones = await _context.DocumentoVersiones
                        .Where(v => v.IdExpediente == id)
                        .ToListAsync(ct);
                    foreach (var version in versiones)
                    {
                        TryDeletePhysicalFile(version.RutaArchivo);
                    }

                    var docsPendientes = await _context.DocumentosPendientesAprobacion
                        .Where(d => d.IdExpediente == id)
                        .ToListAsync(ct);
                    foreach (var doc in docsPendientes)
                    {
                        TryDeletePhysicalFile(doc.RutaArchivo);
                    }

                    var documentos = await _context.Documentos
                        .Where(d => d.IdExpediente == id)
                        .ToListAsync(ct);
                    foreach (var doc in documentos)
                    {
                        TryDeletePhysicalFile(doc.RutaArchivo);
                    }

                    if (versiones.Count > 0)
                    {
                        _context.DocumentoVersiones.RemoveRange(versiones);
                    }

                    if (docsPendientes.Count > 0)
                    {
                        _context.DocumentosPendientesAprobacion.RemoveRange(docsPendientes);
                    }

                    var historiales = await _context.Historiales
                        .Where(h => h.IdExpediente == id)
                        .ToListAsync(ct);
                    if (historiales.Count > 0)
                    {
                        _context.Historiales.RemoveRange(historiales);
                    }

                    var conyuges = await _context.Conyuges
                        .Where(c => c.IdExpediente == id)
                        .ToListAsync(ct);
                    if (conyuges.Count > 0)
                    {
                        _context.Conyuges.RemoveRange(conyuges);
                    }

                    var pagos = await _context.Pagos
                        .Where(p => p.IdExpediente == id)
                        .ToListAsync(ct);
                    if (pagos.Count > 0)
                    {
                        _context.Pagos.RemoveRange(pagos);
                    }

                    if (documentos.Count > 0)
                    {
                        _context.Documentos.RemoveRange(documentos);
                    }

                    var eventosCalendario = await _context.EventosCalendario
                        .Where(ev => ev.IdExpediente == id)
                        .ToListAsync(ct);
                    if (eventosCalendario.Count > 0)
                    {
                        _context.EventosCalendario.RemoveRange(eventosCalendario);
                    }

                    _context.Expedientes.Remove(expediente);
                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch
                {
                    await transaction.RollbackAsync(ct);
                    throw;
                }
            });

            TempData["ExpedienteOk"] = $"Expediente «{codigo}» eliminado permanentemente.";
        }
        catch (DbUpdateException)
        {
            TempData["ExpedienteOk"] = "No se pudo eliminar el expediente por dependencias del sistema.";
        }

        return RedirectToAction(nameof(Index));
    }

    private void TryDeletePhysicalFile(string? rutaArchivo)
    {
        if (string.IsNullOrWhiteSpace(rutaArchivo)) return;

        var normalized = rutaArchivo.Trim().TrimStart('/').Replace('/', Path.DirectorySeparatorChar);

        var candidates = new List<string>
        {
            Path.Combine(_env.ContentRootPath, "App_Data", normalized),
        };

        if (!string.IsNullOrEmpty(_env.WebRootPath))
        {
            candidates.Add(Path.Combine(_env.WebRootPath, normalized));
        }

        foreach (var fullPath in candidates)
        {
            try
            {
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                    return;
                }
            }
            catch
            {
                // Continuar con otras rutas posibles; el registro igual se elimina de BD.
            }
        }
    }

    private async Task PopulateCatalogAsync(int? tipoId, int? estadoId, CancellationToken ct)
    {
        ViewBag.TiposExpediente = await _catalog.GetTiposForSelectAsync(tipoId, ct);
        ViewBag.EstadosExpediente = await _catalog.GetEstadosForSelectAsync(estadoId, ct);
    }

    private async Task PopulateClientesSelectAsync(int? selectedId, CancellationToken ct)
    {
        var clientes = await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.IdRolNavigation)
            .Where(u => u.Activo && u.IdRolNavigation.NombreRol == RoleNames.Cliente)
            .OrderBy(u => u.Nombre)
            .Select(u => new { u.IdUsuario, u.Nombre, u.Correo })
            .ToListAsync(ct);

        ViewBag.ClientesSelect = new SelectList(
            clientes.Select(c => new { c.IdUsuario, Texto = $"{c.Nombre} ({c.Correo})" }),
            "IdUsuario",
            "Texto",
            selectedId);
    }
}
