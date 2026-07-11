using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Expedientes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.PortalCliente)]
public class ClienteController : Controller
{
    private readonly IExpedienteQueryService _expedienteQuery;
    private readonly ApplicationDbContext _context;

    public ClienteController(IExpedienteQueryService expedienteQuery, ApplicationDbContext context)
    {
        _expedienteQuery = expedienteQuery;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);

        var filter = new ExpedienteListFilter
        {
            UserId = userId,
            IsAdmin = false,
            IsCliente = true,
            Page = 1,
            PageSize = 10,
        };

        var expedientes = await _expedienteQuery.GetPagedAsync(filter, ct);

        var docsPendientes = await _context.DocumentosPendientesAprobacion
            .AsNoTracking()
            .CountAsync(d => d.IdUsuarioEnvia == userId && d.Estado == "Pendiente", ct);

        ViewBag.DocsPendientes = docsPendientes;
        return View(expedientes);
    }
}
