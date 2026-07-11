using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Expedientes;
using BreakSystem.Web.Services.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers.Api;

[ApiController]
[Route("api/expedientes")]
[IgnoreAntiforgeryToken]
[Authorize(AuthenticationSchemes = AuthSchemes.Smart)]
[Produces("application/json")]
public class ExpedientesApiController : ControllerBase
{
    private readonly IExpedienteQueryService _query;
    private readonly ApplicationDbContext _db;
    private readonly ITenantContext _tenant;

    public ExpedientesApiController(
        IExpedienteQueryService query,
        ApplicationDbContext db,
        ITenantContext tenant)
    {
        _query = query;
        _db = db;
        _tenant = tenant;
    }
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] int? estadoId, CancellationToken ct)
    {
        var filter = BuildFilter(q, estadoId);
        filter = new ExpedienteListFilter
        {
            UserId = filter.UserId,
            IsAdmin = filter.IsAdmin,
            IsCliente = filter.IsCliente,
            Search = filter.Search,
            EstadoId = filter.EstadoId,
            Page = 1,
            PageSize = 50,
        };
        var page = await _query.GetPagedAsync(filter, ct);

        return Ok(page.Items.Select(e => new
        {
            e.IdExpediente,
            e.CodigoExpediente,
            tipo = e.TipoExpediente?.Nombre,
            estado = e.IdEstadoNavigation?.NombreEstado,
            e.FechaRegistro,
            e.Activo,
        }));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var expediente = await _db.Expedientes
            .AsNoTracking()
            .Include(e => e.TipoExpediente)
            .Include(e => e.IdEstadoNavigation)
            .FirstOrDefaultAsync(e => e.IdExpediente == id, ct);

        if (expediente is null)
        {
            return NotFound();
        }

        if (_tenant.IsMultiTenantEnabled
            && _tenant.TenantId is int tenantId
            && expediente.IdTenant != tenantId)
        {
            return Forbid();
        }

        if (!ExpedienteAccess.CanView(expediente, userId, User.IsAdministrador(), User.IsCliente()))
        {
            return Forbid();
        }

        return Ok(new
        {
            expediente.IdExpediente,
            expediente.CodigoExpediente,
            expediente.Descripcion,
            tipo = expediente.TipoExpediente?.Nombre,
            estado = expediente.IdEstadoNavigation?.NombreEstado,
            expediente.FechaRegistro,
            expediente.FechaAudiencia,
            expediente.Activo,
        });
    }

    private ExpedienteListFilter BuildFilter(string? q, int? estadoId) => new()
    {
        UserId = CurrentUser.GetIdOrZero(User),
        IsAdmin = User.IsAdministrador(),
        IsCliente = User.IsCliente(),
        Search = q,
        EstadoId = estadoId,
        Page = 1,
        PageSize = 50,
    };
}
