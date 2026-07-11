namespace BreakSystem.Web.Authorization;

/// <summary>
/// Nombres de políticas de rate limiting usadas por <c>[EnableRateLimiting(...)]</c>.
/// Centralizar evita typos entre el registro en <c>Program.cs</c> y los controladores.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>Endpoints de autenticación sensibles (login, recuperación, 2FA): ventana fija por IP.</summary>
    public const string Auth = "auth";
}
