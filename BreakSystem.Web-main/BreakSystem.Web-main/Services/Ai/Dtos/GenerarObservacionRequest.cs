using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Services.Ai.Dtos;

public sealed class GenerarObservacionRequest
{
    public string? DocumentoFaltante { get; set; }
    public string? DocumentoVencido { get; set; }
    public bool PagoNoRegistrado { get; set; }
    public List<string>? DatosInconsistentes { get; set; }
}

public sealed class GenerarObservacionResponse
{
    public string Observacion { get; set; } = string.Empty;
}
