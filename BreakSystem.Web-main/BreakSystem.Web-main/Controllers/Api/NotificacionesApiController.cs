using BreakSystem.Web.Authorization;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BreakSystem.Web.Controllers.Api;

[ApiController]
[Route("api/notificaciones")]
[IgnoreAntiforgeryToken]
[Authorize(AuthenticationSchemes = AuthSchemes.Smart)]
[Produces("application/json")]
public class NotificacionesApiController : ControllerBase
{
    private readonly INotificationService _notifications;

    public NotificacionesApiController(INotificationService notifications)
    {
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<IActionResult> Resumen(CancellationToken ct)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var resumen = await _notifications.GetResumenAsync(
            userId,
            User.IsAdministrador(),
            ct);

        return Ok(resumen);
    }

    [HttpPost("{id:int}/leida")]
    public async Task<IActionResult> MarcarLeida(int id, CancellationToken ct)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var ok = await _notifications.MarcarLeidaAsync(userId, id, ct);
        return ok ? Ok() : NotFound();
    }
}
