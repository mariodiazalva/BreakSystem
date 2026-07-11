using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.SoloAdmin)]
public class TenantsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditService _audit;
    private readonly IConfiguration _config;

    public TenantsController(ApplicationDbContext context, IAuditService audit, IConfiguration config)
    {
        _context = context;
        _audit = audit;
        _config = config;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var items = await _context.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Nombre)
            .Select(t => new TenantListItemViewModel
            {
                IdTenant = t.IdTenant,
                Codigo = t.Codigo,
                Nombre = t.Nombre,
                Activo = t.Activo,
                UsuariosCount = t.Usuarios.Count,
                ExpedientesCount = t.Expedientes.Count,
            })
            .ToListAsync(ct);

        ViewBag.TenancyEnabled = _config.GetValue<bool>("Tenancy:Enabled");
        return View(new TenantsIndexViewModel { Items = items });
    }

    [HttpGet]
    public IActionResult Create() => View(new TenantFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TenantFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Create", model);

        var codigo = model.Codigo.Trim().ToLowerInvariant();
        if (await _context.Tenants.AnyAsync(t => t.Codigo == codigo, ct))
        {
            ModelState.AddModelError(nameof(model.Codigo), "Ese código ya está en uso.");
            return View("Create", model);
        }

        _context.Tenants.Add(new Tenant
        {
            Codigo = codigo,
            Nombre = model.Nombre.Trim(),
            Activo = model.Activo,
        });
        await _context.SaveChangesAsync(ct);
        await LogAsync("Despacho creado", model.Nombre, ct);
        TempData["TenantMsg"] = "Despacho registrado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var tenant = await _context.Tenants.FindAsync([id], ct);
        if (tenant is null) return NotFound();

        return View("Create", new TenantFormViewModel
        {
            IdTenant = tenant.IdTenant,
            Codigo = tenant.Codigo,
            Nombre = tenant.Nombre,
            Activo = tenant.Activo,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TenantFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Create", model);

        var tenant = await _context.Tenants.FindAsync([model.IdTenant], ct);
        if (tenant is null) return NotFound();

        var codigo = model.Codigo.Trim().ToLowerInvariant();
        if (await _context.Tenants.AnyAsync(t => t.Codigo == codigo && t.IdTenant != model.IdTenant, ct))
        {
            ModelState.AddModelError(nameof(model.Codigo), "Ese código ya está en uso.");
            return View("Create", model);
        }

        if (tenant.IdTenant == 1 && !model.Activo)
        {
            ModelState.AddModelError(nameof(model.Activo), "No se puede desactivar el despacho principal.");
            return View("Create", model);
        }

        tenant.Codigo = codigo;
        tenant.Nombre = model.Nombre.Trim();
        tenant.Activo = model.Activo;
        await _context.SaveChangesAsync(ct);
        await LogAsync("Despacho actualizado", model.Nombre, ct);
        TempData["TenantMsg"] = "Despacho actualizado.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LogAsync(string accion, string nombre, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrNull(User);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.LogSystemAsync(userId, "Despachos", accion, nombre, ipAddress: ip, ct: ct);
    }
}
