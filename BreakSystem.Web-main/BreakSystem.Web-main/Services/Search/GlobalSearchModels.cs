namespace BreakSystem.Web.Services.Search;

public class GlobalSearchFilter
{
    public int UserId { get; init; }
    public bool IsAdmin { get; init; }
    public string? Query { get; init; }
    public int MaxResults { get; init; } = 12;
}

public class GlobalSearchResultItem
{
    public string Title { get; init; } = "";
    public string? Subtitle { get; init; }
    public string Url { get; init; } = "";
    public string Category { get; init; } = "";
}

public class GlobalSearchResult
{
    public IReadOnlyList<GlobalSearchResultItem> Items { get; init; } = Array.Empty<GlobalSearchResultItem>();
    public int TotalCount { get; init; }
    public bool HasQuery => !string.IsNullOrWhiteSpace(Query);
    public string? Query { get; init; }
}
