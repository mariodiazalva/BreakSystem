namespace BreakSystem.Web.Models;

public class MisDocumentosViewModel
{
    public List<DocumentoPendienteAprobacion> Documentos { get; set; } = new();

    public string? EstadoFiltro { get; set; }

    public int Total { get; set; }

    public int Pendientes { get; set; }

    public int Aprobados { get; set; }

    public int Rechazados { get; set; }

    public bool AiDisponible { get; set; }

    public bool UsaOpenAi { get; set; }
}
