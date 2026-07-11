using BreakSystem.Web.Authorization;
using BreakSystem.Web.Services.Search;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BreakSystem.Web.Controllers;

[Authorize]
public class SearchController : Controller
{
    private readonly IGlobalSearchService _search;

    public SearchController(IGlobalSearchService search)
    {
        _search = search;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? q, CancellationToken ct)
    {
        var filter = new GlobalSearchFilter
        {
            UserId = CurrentUser.GetIdOrZero(User),
            IsAdmin = User.IsAdministrador(),
            Query = q,
        };

        var result = await _search.SearchAsync(filter, ct);
        return View(result);
    }
}
