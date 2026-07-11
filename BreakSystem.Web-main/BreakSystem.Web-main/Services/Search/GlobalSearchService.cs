using BreakSystem.Web.Services.Expedientes;

namespace BreakSystem.Web.Services.Search;

public class GlobalSearchService : IGlobalSearchService
{
    private readonly IExpedienteQueryService _expedientes;

    public GlobalSearchService(IExpedienteQueryService expedientes)
    {
        _expedientes = expedientes;
    }

    public async Task<GlobalSearchResult> SearchAsync(GlobalSearchFilter filter, CancellationToken ct = default)
    {
        var query = filter.Query?.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            return new GlobalSearchResult { Query = query };
        }

        var listFilter = new ExpedienteListFilter
        {
            UserId = filter.UserId,
            IsAdmin = filter.IsAdmin,
            Search = query,
            Page = 1,
            PageSize = filter.MaxResults,
        };

        var paged = await _expedientes.GetPagedAsync(listFilter, ct);
        var items = paged.Items.Select(e => new GlobalSearchResultItem
        {
            Title = e.CodigoExpediente,
            Subtitle = e.Descripcion ?? e.IdEstadoNavigation?.NombreEstado,
            Url = $"/Expedientes/Details/{e.IdExpediente}",
            Category = "Expediente",
        }).ToList();

        return new GlobalSearchResult
        {
            Query = query,
            Items = items,
            TotalCount = paged.TotalCount,
        };
    }
}
