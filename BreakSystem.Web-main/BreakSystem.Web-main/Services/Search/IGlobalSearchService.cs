namespace BreakSystem.Web.Services.Search;

/// <summary>
/// Búsqueda global unificada (Fase 5). Por ahora indexa expedientes; extensible a documentos y usuarios.
/// </summary>
public interface IGlobalSearchService
{
    Task<GlobalSearchResult> SearchAsync(GlobalSearchFilter filter, CancellationToken ct = default);
}
