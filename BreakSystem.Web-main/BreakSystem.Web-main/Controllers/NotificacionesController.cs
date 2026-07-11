using BreakSystem.Web.Authorization;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BreakSystem.Web.Controllers;

[Authorize]
[Route("[controller]")]
public class NotificacionesController : Controller
{
    private readonly INotificationService _notifications;

    public NotificacionesController(INotificationService notifications) => _notifications = notifications;

    [HttpGet("Resumen")]
    public async Task<IActionResult> Resumen(CancellationToken ct)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var resumen = await _notifications.GetResumenAsync(userId, User.IsAdministrador(), ct);
        return Json(resumen);
    }

    [HttpPost("MarcarLeida/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarcarLeida(int id, CancellationToken ct)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var ok = await _notifications.MarcarLeidaAsync(userId, id, ct);
        return ok ? Ok() : NotFound();
    }

    [HttpPost("MarcarTodasLeidas")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarcarTodasLeidas(CancellationToken ct)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        await _notifications.MarcarTodasLeidasAsync(userId, ct);
        return Ok();
    }
}
