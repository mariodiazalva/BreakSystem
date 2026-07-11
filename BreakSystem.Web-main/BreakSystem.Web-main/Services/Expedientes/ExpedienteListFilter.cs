namespace BreakSystem.Web.Services.Expedientes;

/// <summary>
/// Criterios de consulta para el listado paginado de expedientes. Mantiene la lógica de
/// autorización (usuario/rol) fuera del controlador y dentro de la capa de aplicación,
/// haciéndola testeable de forma aislada.
/// </summary>
public class ExpedienteListFilter
{
    /// <summary>Id del usuario autenticado (para filtrar por creador cuando no es admin).</summary>
    public int UserId { get; init; }

    /// <summary>Si es administrador ve todos los expedientes; si no, solo los propios.</summary>
    public bool IsAdmin { get; init; }

    /// <summary>Usuario con rol Cliente: solo expedientes donde IdUsuarioCliente coincide.</summary>
    public bool IsCliente { get; init; }

    /// <summary>Texto libre que se busca en código y descripción.</summary>
    public string? Search { get; init; }

    /// <summary>Filtro opcional por estado.</summary>
    public int? EstadoId { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 15;
}
