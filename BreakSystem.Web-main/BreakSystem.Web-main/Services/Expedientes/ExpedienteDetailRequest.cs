using BreakSystem.Web.Models;

namespace BreakSystem.Web.Services.Expedientes;

public class ExpedienteDetailRequest
{
    public int IdExpediente { get; init; }
    public int UserId { get; init; }
    public bool IsAdmin { get; init; }
    public bool IsCliente { get; init; }
}

public enum ExpedienteDetailError
{
    None,
    NotFound,
    Forbidden,
}

public class ExpedienteDetailResult
{
    public ExpedienteDetailError Error { get; init; }
    public ExpedienteDetalleViewModel? ViewModel { get; init; }
    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>? TiposPagoSelect { get; init; }

    public static ExpedienteDetailResult Fail(ExpedienteDetailError error) => new() { Error = error };

    public static ExpedienteDetailResult Ok(
        ExpedienteDetalleViewModel vm,
        IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> tiposPago) =>
        new() { Error = ExpedienteDetailError.None, ViewModel = vm, TiposPagoSelect = tiposPago };
}
