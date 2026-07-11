using System.Security.Claims;

namespace BreakSystem.Web.Authorization;

/// <summary>
/// Helper para leer el ID del usuario autenticado desde un <see cref="ClaimsPrincipal"/>.
/// Centraliza el patrón <c>FindFirstValue(NameIdentifier)</c> + <c>int.TryParse</c>
/// que estaba duplicado en todos los controladores.
/// </summary>
public static class CurrentUser
{
    public static int? GetIdOrNull(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : null;
    }

    public static int GetIdOrZero(ClaimsPrincipal user) => GetIdOrNull(user) ?? 0;

    public static bool TryGetId(ClaimsPrincipal user, out int userId)
    {
        var id = GetIdOrNull(user);
        userId = id ?? 0;
        return id.HasValue;
    }
}
