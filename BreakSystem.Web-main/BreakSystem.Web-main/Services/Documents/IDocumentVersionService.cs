namespace BreakSystem.Web.Services.Documents;

public record DocumentVersionRecordRequest(
    int IdExpediente,
    int IdTipoDocumento,
    int IdUsuario,
    string NombreArchivo,
    string RutaArchivo,
    int? IdDocumentoPendiente = null,
    int? IdDocumento = null);

public class DocumentVersionSummary
{
    public int Version { get; set; }
    public string NombreArchivo { get; set; } = "";
    public DateTime CreadoUtc { get; set; }
    public int IdUsuario { get; set; }
    public int? IdDocumentoPendiente { get; set; }
}

/// <summary>
/// Registro y consulta del historial de versiones de documentos (Fase 5).
/// </summary>
public interface IDocumentVersionService
{
    Task<int> RecordVersionAsync(DocumentVersionRecordRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentVersionSummary>> GetHistoryAsync(
        int idExpediente,
        int idTipoDocumento,
        CancellationToken ct = default);
}
