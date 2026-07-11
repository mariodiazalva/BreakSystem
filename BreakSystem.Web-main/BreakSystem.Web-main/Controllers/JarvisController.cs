using BreakSystem.Web.Authorization;
using BreakSystem.Web.Services.Ai;
using BreakSystem.Web.Services.Ai.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BreakSystem.Web.Controllers;

/// <summary>
/// API del asistente «Jarvis» (widget flotante). Acepta usuarios anónimos para
/// poder ayudar también en las páginas públicas; el servicio limita las consultas
/// de datos a usuarios autenticados según su rol.
/// </summary>
[AllowAnonymous]
[Route("api/jarvis")]
public class JarvisController : Controller
{
    private const int MaxMessageLength = 2000;
    private const int MaxHistoryTurns = 20;

    private readonly IJarvisService _jarvis;

    public JarvisController(IJarvisService jarvis)
    {
        _jarvis = jarvis;
    }

    [HttpPost("ask")]
    [IgnoreAntiforgeryToken] // Endpoint de solo lectura; debe funcionar también sin sesión.
    public async Task<IActionResult> Ask([FromBody] JarvisAskRequest request, CancellationToken ct = default)
    {
        var message = (request?.Message ?? string.Empty).Trim();
        if (message.Length > MaxMessageLength)
        {
            message = message[..MaxMessageLength];
        }

        var history = (request?.History ?? new List<JarvisChatMessage>())
            .Where(h => !string.IsNullOrWhiteSpace(h.Content))
            .TakeLast(MaxHistoryTurns)
            .Select(h => new JarvisChatMessage
            {
                Role = string.Equals(h.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user",
                Content = h.Content.Trim().Length > MaxMessageLength
                    ? h.Content.Trim()[..MaxMessageLength]
                    : h.Content.Trim(),
            })
            .ToList();

        var context = new JarvisContext
        {
            IsAuthenticated = User.Identity?.IsAuthenticated == true,
            UserId = CurrentUser.GetIdOrNull(User),
            UserName = User.Identity?.Name,
            IsAdmin = User.IsAdministrador(),
            IsStaff = User.HasStaffAccess(),
            IsCliente = User.IsCliente(),
            Message = message,
            Path = request?.Path,
            History = history,
        };

        var respuesta = await _jarvis.AskAsync(context, ct);
        return Ok(respuesta);
    }
}
