namespace BreakSystem.Web.Services.Ai;

/// <summary>
/// Punto de extensión para IA sobre documentos (Fase 6). La implementación por defecto es no-op
/// hasta configurar un proveedor (OpenAI, Azure OpenAI, etc.) vía <c>Ai:Provider</c>.
/// </summary>
public interface IDocumentAiService
{
    bool IsAvailable { get; }

    /// <summary>Indica si las respuestas provienen de un proveedor externo (p. ej. OpenAI).</summary>
    bool UsesExternalProvider { get; }

    Task<string?> SummarizeAsync(string documentText, CancellationToken ct = default);

    Task<string?> ClassifyDocumentTypeAsync(string documentText, CancellationToken ct = default);
}
