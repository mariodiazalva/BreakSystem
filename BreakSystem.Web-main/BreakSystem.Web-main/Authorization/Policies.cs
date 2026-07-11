namespace BreakSystem.Web.Authorization;

/// <summary>
/// Nombres de políticas de autorización usadas por <c>[Authorize(Policy = ...)]</c>.
/// Centralizar evita typos y facilita futuros cambios de criterio (claims, requirements, etc.).
/// </summary>
public static class Policies
{
    /// <summary>Solo usuarios con rol Administrador.</summary>
    public const string SoloAdmin = "SoloAdmin";

    /// <summary>Administrador o Asistente. Acceso al menú/panel administrativo.</summary>
    public const string PersonalInterno = "PersonalInterno";

    /// <summary>Cliente: consulta de expedientes asignados.</summary>
    public const string PortalCliente = "PortalCliente";
}
