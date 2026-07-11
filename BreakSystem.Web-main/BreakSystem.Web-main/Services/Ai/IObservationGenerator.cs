namespace BreakSystem.Web.Services.Ai;

public interface IObservationGenerator
{
    string GenerateObservation(ObservationContext context);
}

public sealed class ObservationContext
{
    public string? DocumentoFaltante { get; set; }
    public string? DocumentoVencido { get; set; }
    public bool PagoNoRegistrado { get; set; }
    public IReadOnlyList<string>? DatosInconsistentes { get; set; }
}
