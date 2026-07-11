namespace BreakSystem.Web.Services.Expedientes;

public class CrearExpedienteCommand
{
    public int UserId { get; init; }
    public int IdTipoExpediente { get; init; }
    public int IdEstado { get; init; }
    public string? Descripcion { get; init; }
}

public class ActualizarExpedienteCommand
{
    public int IdExpediente { get; init; }
    public int UserId { get; init; }
    public bool IsAdmin { get; init; }
    public int IdTipoExpediente { get; init; }
    public int IdEstado { get; init; }
    public string? Descripcion { get; init; }
    public int? IdUsuarioCliente { get; init; }
}

public enum ExpedienteCommandError
{
    None,
    NotFound,
    Forbidden,
    InvalidEstado,
    InvalidTipo,
}

public class ExpedienteCommandResult
{
    public bool Success => Error == ExpedienteCommandError.None;
    public ExpedienteCommandError Error { get; init; }
    public Models.Expediente? Entity { get; init; }

    public static ExpedienteCommandResult Ok(Models.Expediente entity) =>
        new() { Error = ExpedienteCommandError.None, Entity = entity };

    public static ExpedienteCommandResult Fail(ExpedienteCommandError error) =>
        new() { Error = error };
}
