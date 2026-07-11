using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.SoloAdmin)]
public class UsuariosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserPresenceService _userPresenceService;
    private readonly LoginAttemptTracker _loginAttempts;
    private readonly IConfiguration _config;
    private readonly PasswordHasher<Usuario> _passwordHasher = new();

    public UsuariosController(
        ApplicationDbContext context,
        UserPresenceService userPresenceService,
        LoginAttemptTracker loginAttempts,
        IConfiguration config)
    {
        _context = context;
        _userPresenceService = userPresenceService;
        _loginAttempts = loginAttempts;
        _config = config;
    }

    [OutputCache(NoStore = true)]
    public async Task<IActionResult> Index(
        string? q = null,
        string? rol = null,
        string? estado = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        MarkCurrentUserSeen();

        var query = _context.Usuarios
            .AsNoTracking()
            .Include(u => u.IdRolNavigation)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u =>
                EF.Functions.Like(u.Nombre, $"%{term}%") ||
                EF.Functions.Like(u.Correo, $"%{term}%"));
        }

        if (!string.IsNullOrWhiteSpace(rol))
        {
            query = query.Where(u => u.IdRolNavigation != null && u.IdRolNavigation.NombreRol == rol);
        }

        if (string.Equals(estado, "activos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(u => u.Activo);
        }
        else if (string.Equals(estado, "inactivos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(u => !u.Activo);
        }

        // Pagina visible.
        var paged = await PagedList<Usuario>.CreateAsync(
            query.OrderBy(u => u.Nombre), page, pageSize, ct);

        // Estadísticas globales (no se ven afectadas por filtros).
        var stats = await _context.Usuarios
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Activos = g.Count(u => u.Activo),
                Inactivos = g.Count(u => !u.Activo)
            })
            .FirstOrDefaultAsync(ct);

        var viewModel = new UsuariosIndexViewModel
        {
            Usuarios = paged.Items
                .Select(u => new UsuarioRowViewModel
                {
                    Usuario = u,
                    EstaEnLinea = _userPresenceService.IsOnline(u.IdUsuario),
                    UltimaActividadUtc = _userPresenceService.GetLastSeenUtc(u.IdUsuario)
                })
                .ToList(),
            Total = stats?.Total ?? 0,
            CuentasActivas = stats?.Activos ?? 0,
            CuentasInactivas = stats?.Inactivos ?? 0,
            EnLineaAhora = _userPresenceService.CountOnlineUsers(paged.Items.Select(u => u.IdUsuario)),
            Busqueda = q,
            Rol = rol,
            Estado = estado,
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalPages = paged.TotalPages
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Details(int? id, CancellationToken ct)
    {
        if (id == null) return NotFound();

        var usuario = await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.IdRolNavigation)
            .FirstOrDefaultAsync(m => m.IdUsuario == id, ct);

        if (usuario == null) return NotFound();
        return View(usuario);
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        ViewData["IdRol"] = await GetRolesSelectListAsync(ct: ct);
        await PopulateTenantSelectAsync(null, ct);
        return View(new CrearUsuarioViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Create(CrearUsuarioViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        var correo = (model.Correo ?? string.Empty).Trim().ToLowerInvariant();
        var exists = await _context.Usuarios.AnyAsync(u => u.Correo == correo, ct);
        if (exists)
        {
            ModelState.AddModelError(nameof(CrearUsuarioViewModel.Correo), "Este correo ya está registrado.");
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        var rolValido = await _context.Roles.AnyAsync(r => r.IdRol == model.IdRol && r.Activo, ct);
        if (!rolValido)
        {
            ModelState.AddModelError(nameof(CrearUsuarioViewModel.IdRol), "El rol seleccionado no es válido.");
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        if (!await IsTenantValidAsync(model.IdTenant, ct))
        {
            ModelState.AddModelError(nameof(CrearUsuarioViewModel.IdTenant), "El despacho seleccionado no es válido.");
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        var usuario = new Usuario
        {
            Nombre = model.Nombre.Trim(),
            Correo = correo,
            IdRol = model.IdRol,
            IdTenant = model.IdTenant,
            Activo = model.Activo,
            FechaCreacion = DateTime.Now,
            PasswordHash = string.Empty
        };
        usuario.PasswordHash = _passwordHasher.HashPassword(usuario, model.Password);

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync(ct);

        TempData["UsuarioMsg"] = $"Usuario «{usuario.Nombre}» creado.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        if (id == null) return NotFound();

        var usuario = await _context.Usuarios.FindAsync(new object?[] { id }, ct);
        if (usuario == null) return NotFound();

        ViewData["IdRol"] = await GetRolesSelectListAsync(usuario.IdRol, ct);
        await PopulateTenantSelectAsync(usuario.IdTenant, ct);
        return View(MapToEditViewModel(usuario));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, EditarUsuarioViewModel model, CancellationToken ct)
    {
        if (id != model.IdUsuario) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        var usuario = await _context.Usuarios.FindAsync(new object?[] { id }, ct);
        if (usuario == null) return NotFound();

        var correo = (model.Correo ?? string.Empty).Trim().ToLowerInvariant();
        var correoEnUso = await _context.Usuarios.AnyAsync(u => u.Correo == correo && u.IdUsuario != id, ct);
        if (correoEnUso)
        {
            ModelState.AddModelError(nameof(EditarUsuarioViewModel.Correo), "Este correo ya está registrado.");
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        if (!await IsTenantValidAsync(model.IdTenant, ct))
        {
            ModelState.AddModelError(nameof(EditarUsuarioViewModel.IdTenant), "El despacho seleccionado no es válido.");
            ViewData["IdRol"] = await GetRolesSelectListAsync(model.IdRol, ct);
            await PopulateTenantSelectAsync(model.IdTenant, ct);
            return View(model);
        }

        usuario.Nombre = model.Nombre.Trim();
        usuario.Correo = correo;
        usuario.IdRol = model.IdRol;
        usuario.IdTenant = model.IdTenant;
        usuario.Activo = model.Activo;

        await _context.SaveChangesAsync(ct);

        TempData["UsuarioMsg"] = $"Usuario «{usuario.Nombre}» actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleActivo(int id, CancellationToken ct)
    {
        var usuario = await _context.Usuarios.FindAsync(new object?[] { id }, ct);
        if (usuario == null) return NotFound();

        if (CurrentUser.TryGetId(User, out var actorId) && actorId == usuario.IdUsuario)
        {
            TempData["UsuarioMsg"] = "No puedes deshabilitar tu propia cuenta.";
            return RedirectToAction(nameof(Index));
        }

        usuario.Activo = !usuario.Activo;
        await _context.SaveChangesAsync(ct);

        if (!usuario.Activo)
        {
            _userPresenceService.MarkOffline(usuario.IdUsuario);
        }

        TempData["UsuarioMsg"] = usuario.Activo
            ? $"Usuario «{usuario.Nombre}» reactivado."
            : $"Usuario «{usuario.Nombre}» deshabilitado.";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> CambiarPassword(int id, CancellationToken ct)
    {
        var usuario = await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.IdUsuario == id, ct);
        if (usuario == null) return NotFound();

        return View(new CambiarPasswordViewModel
        {
            IdUsuario = usuario.IdUsuario,
            NombreUsuario = usuario.Nombre,
            Correo = usuario.Correo
        });
    }

    [HttpPost]
    public async Task<IActionResult> CambiarPassword(CambiarPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var usuario = await _context.Usuarios.FindAsync(new object?[] { model.IdUsuario }, ct);
        if (usuario == null) return NotFound();

        usuario.PasswordHash = _passwordHasher.HashPassword(usuario, model.NuevaPassword);
        await _context.SaveChangesAsync(ct);

        // Reinicia bloqueos por intentos fallidos para esta cuenta.
        _loginAttempts.Reset(LoginAttemptTracker.BuildKey(usuario.Correo, null));

        TempData["UsuarioMsg"] = $"Contraseña de «{usuario.Nombre}» actualizada.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int? id, CancellationToken ct)
    {
        if (id == null) return NotFound();

        var usuario = await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.IdRolNavigation)
            .FirstOrDefaultAsync(m => m.IdUsuario == id, ct);

        if (usuario == null) return NotFound();
        return View(usuario);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id, Usuario model, CancellationToken ct)
    {
        id = id != 0 ? id : model.IdUsuario;
        if (id == 0)
        {
            return RedirectToAction(nameof(Index));
        }

        if (!CurrentUser.TryGetId(User, out var actorId))
        {
            TempData["UsuarioMsg"] = "No se pudo identificar la sesión actual.";
            return RedirectToAction(nameof(Index));
        }

        if (actorId == id)
        {
            TempData["UsuarioMsg"] = "No puedes eliminar tu propia cuenta.";
            return RedirectToAction(nameof(Index));
        }

        var usuario = await _context.Usuarios.FindAsync(new object?[] { id }, ct);
        if (usuario == null)
        {
            TempData["UsuarioMsg"] = "El usuario ya no existe.";
            return RedirectToAction(nameof(Index));
        }

        var nombre = usuario.Nombre;

        try
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(ct);
                try
                {
                    var docsPendientes = await _context.DocumentosPendientesAprobacion
                        .Where(d => d.IdUsuarioEnvia == id)
                        .ToListAsync(ct);
                    if (docsPendientes.Count > 0)
                    {
                        _context.DocumentosPendientesAprobacion.RemoveRange(docsPendientes);
                    }

                    await _context.Historiales
                        .Where(h => h.IdUsuario == id)
                        .ExecuteUpdateAsync(s => s.SetProperty(h => h.IdUsuario, actorId), ct);

                    await _context.Expedientes
                        .Where(e => e.IdUsuarioCreador == id)
                        .ExecuteUpdateAsync(s => s.SetProperty(e => e.IdUsuarioCreador, actorId), ct);

                    var userToDelete = await _context.Usuarios.FindAsync(new object?[] { id }, ct);
                    if (userToDelete == null)
                    {
                        await transaction.RollbackAsync(ct);
                        return;
                    }

                    _context.Usuarios.Remove(userToDelete);
                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch
                {
                    await transaction.RollbackAsync(ct);
                    throw;
                }
            });

            _userPresenceService.MarkOffline(id);
            TempData["UsuarioMsg"] = $"Usuario «{nombre}» eliminado permanentemente.";
        }
        catch (DbUpdateException)
        {
            TempData["UsuarioMsg"] = "No se pudo eliminar el usuario por dependencias del sistema.";
        }

        return RedirectToAction(nameof(Index));
    }

    private void MarkCurrentUserSeen()
    {
        if (CurrentUser.TryGetId(User, out var id))
        {
            _userPresenceService.MarkSeen(id);
        }
    }

    private static EditarUsuarioViewModel MapToEditViewModel(Usuario usuario) => new()
    {
        IdUsuario = usuario.IdUsuario,
        Nombre = usuario.Nombre,
        Correo = usuario.Correo,
        IdRol = usuario.IdRol,
        IdTenant = usuario.IdTenant,
        Activo = usuario.Activo,
        FechaCreacion = usuario.FechaCreacion
    };

    private async Task PopulateTenantSelectAsync(int? selectedId, CancellationToken ct)
    {
        var tenants = await _context.Tenants
            .AsNoTracking()
            .Where(t => t.Activo)
            .OrderBy(t => t.Nombre)
            .ToListAsync(ct);

        ViewData["IdTenant"] = selectedId.HasValue
            ? new SelectList(tenants, "IdTenant", "Nombre", selectedId.Value)
            : new SelectList(tenants, "IdTenant", "Nombre");
        ViewData["ShowTenantField"] = tenants.Count > 1 || _config.GetValue<bool>("Tenancy:Enabled");
    }

    private Task<bool> IsTenantValidAsync(int idTenant, CancellationToken ct) =>
        _context.Tenants.AnyAsync(t => t.IdTenant == idTenant && t.Activo, ct);

    private async Task<SelectList> GetRolesSelectListAsync(int? selectedIdRol = null, CancellationToken ct = default)
    {
        var roles = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Activo)
            .OrderBy(r => r.NombreRol)
            .ToListAsync(ct);

        return selectedIdRol.HasValue
            ? new SelectList(roles, "IdRol", "NombreRol", selectedIdRol.Value)
            : new SelectList(roles, "IdRol", "NombreRol");
    }
}
