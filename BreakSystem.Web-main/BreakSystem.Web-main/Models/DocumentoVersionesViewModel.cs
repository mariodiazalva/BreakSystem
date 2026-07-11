using BreakSystem.Web.Services.Documents;

namespace BreakSystem.Web.Models;

public class DocumentoVersionesViewModel
{
    public int IdExpediente { get; set; }
    public string CodigoExpediente { get; set; } = "";
    public int IdTipoDocumento { get; set; }
    public string TipoDocumentoNombre { get; set; } = "";
    public IReadOnlyList<DocumentVersionSummary> Versiones { get; set; } = Array.Empty<DocumentVersionSummary>();
    public bool AiDisponible { get; set; }
    public string? AiMensaje { get; set; }
}
