namespace BreakSystem.Web.Services.Ai;

/// <summary>Implementación vacía: devuelve null hasta integrar un proveedor de IA real.</summary>
public sealed class NoOpDocumentAiService : IDocumentAiService
{
    public bool IsAvailable => false;

    public bool UsesExternalProvider => false;

    public Task<string?> SummarizeAsync(string documentText, CancellationToken ct = default)
        => Task.FromResult<string?>(null);

    public Task<string?> ClassifyDocumentTypeAsync(string documentText, CancellationToken ct = default)
        => Task.FromResult<string?>(null);
}
