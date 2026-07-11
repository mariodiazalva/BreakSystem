using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.SoloAdmin)]
public class AuditoriaController : Controller
{
    private readonly ApplicationDbContext _context;

    public AuditoriaController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? q = null,
        string? modulo = null,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);

        var query = _context.AuditoriaGlobal
            .AsNoTracking()
            .Include(a => a.IdUsuarioNavigation)
            .Include(a => a.IdExpedienteNavigation)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a =>
                EF.Functions.Like(a.Accion, $"%{term}%")
                || (a.Detalle != null && EF.Functions.Like(a.Detalle, $"%{term}%"))
                || (a.IdUsuarioNavigation != null && EF.Functions.Like(a.IdUsuarioNavigation.Nombre, $"%{term}%")));
        }

        if (!string.IsNullOrWhiteSpace(modulo))
        {
            query = query.Where(a => a.Modulo == modulo);
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.Fecha)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditoriaItemDto
            {
                Fecha = a.Fecha,
                Modulo = a.Modulo,
                Accion = a.Accion,
                Detalle = a.Detalle,
                UsuarioNombre = a.IdUsuarioNavigation != null ? a.IdUsuarioNavigation.Nombre : null,
                ExpedienteCodigo = a.IdExpedienteNavigation != null ? a.IdExpedienteNavigation.CodigoExpediente : null,
                IpAddress = a.IpAddress,
            })
            .ToListAsync(ct);

        ViewBag.Modulos = await _context.AuditoriaGlobal
            .AsNoTracking()
            .Select(a => a.Modulo)
            .Distinct()
            .OrderBy(m => m)
            .ToListAsync(ct);

        var vm = new AuditoriaIndexViewModel
        {
            Q = q,
            Modulo = modulo,
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            Items = items,
        };

        return View(vm);
    }
}
