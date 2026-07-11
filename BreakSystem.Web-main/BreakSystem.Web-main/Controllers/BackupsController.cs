using BreakSystem.Web.Authorization;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Backup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.SoloAdmin)]
public class BackupsController : Controller
{
    private readonly IDataBackupService _backup;
    private readonly IAuditService _audit;

    public BackupsController(IDataBackupService backup, IAuditService audit)
    {
        _backup = backup;
        _audit = audit;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Download(CancellationToken ct)
    {
        var (content, fileName) = await _backup.ExportJsonArchiveAsync(ct);

        var userId = CurrentUser.GetIdOrNull(User);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.LogSystemAsync(userId, "Respaldo", "Exportación JSON", fileName, ipAddress: ip, ct: ct);

        return File(content, "application/zip", fileName);
    }
}
