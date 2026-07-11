namespace BreakSystem.Web.Models;

/// <summary>
/// Historial de versiones de un documento dentro de un expediente (Fase 5).
/// Cada subida incrementa la versión para el par expediente + tipo de documento.
/// </summary>
public class DocumentoVersion
{
    public int IdDocumentoVersion { get; set; }

    public int IdExpediente { get; set; }

    public int IdTipoDocumento { get; set; }

    public int Version { get; set; }

    public string NombreArchivo { get; set; } = null!;

    public string RutaArchivo { get; set; } = null!;

    public DateTime CreadoUtc { get; set; }

    public int IdUsuario { get; set; }

    public int? IdDocumentoPendiente { get; set; }

    public int? IdDocumento { get; set; }

    public virtual Expediente? Expediente { get; set; }

    public virtual Usuario? Usuario { get; set; }
}
