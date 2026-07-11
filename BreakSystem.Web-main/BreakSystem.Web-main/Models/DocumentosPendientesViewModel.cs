namespace BreakSystem.Web.Models;

public class DocumentosPendientesViewModel
{
    public PagedList<DocumentoPendienteAprobacion> Documentos { get; set; } =
        PagedList<DocumentoPendienteAprobacion>.Empty(1, 20);

    public string? Busqueda { get; set; }
    public string? Estado { get; set; }

    public int CountPendiente { get; set; }
    public int CountAprobado { get; set; }
    public int CountRechazado { get; set; }
}
