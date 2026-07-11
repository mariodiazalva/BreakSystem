using System.Security.Claims;

namespace BreakSystem.Web.Authorization;

public static class ClaimsPrincipalExtensions
{
    public static bool IsAdministrador(this ClaimsPrincipal user) =>
        user.IsInRole(RoleNames.Administrador);

    public static bool IsAsistente(this ClaimsPrincipal user) =>
        user.IsInRole(RoleNames.Asistente);

    public static bool IsCliente(this ClaimsPrincipal user) =>
        user.IsInRole(RoleNames.Cliente);

    /// <summary>Acceso al menú y panel de administración (alcance de datos según rol).</summary>
    public static bool HasStaffAccess(this ClaimsPrincipal user) =>
        user.IsAdministrador() || user.IsAsistente();

    /// <summary>Personal interno o cliente autenticado (acceso al portal).</summary>
    public static bool HasPortalAccess(this ClaimsPrincipal user) =>
        user.HasStaffAccess() || user.IsCliente();

    /// <summary>Revisión y aprobación de documentos de todos los usuarios.</summary>
    public static bool CanReviewAllDocuments(this ClaimsPrincipal user) =>
        user.IsAdministrador();
}
