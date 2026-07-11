using System.Text.Json;
using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Reportes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace BreakSystem.Web.Controllers;

[Authorize(Policy = Policies.PersonalInterno)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly IDistributedCache _cache;
    private readonly IAdminDashboardReportService _dashboardReport;

    private const string AnaliticaCacheKey = "dashboard:analitica:v1";

    public AdminController(
        ApplicationDbContext context,
        IWebHostEnvironment env,
        IAuditService audit,
        INotificationService notifications,
        IDistributedCache cache,
        IAdminDashboardReportService dashboardReport)
    {
        _context = context;
        _env = env;
        _audit = audit;
        _notifications = notifications;
        _cache = cache;
        _dashboardReport = dashboardReport;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var inicioSemana = today.AddDays(-(int)today.DayOfWeek);

        var documentos = ScopeDocumentos();

        // Una sola pasada al servidor: agrupamos por (Estado, día) y proyectamos contadores.
        var stats = await documentos
            .GroupBy(d => 1)
            .Select(g => new
            {
                Pendientes = g.Count(d => d.Estado == "Pendiente"),
                AprobadosHoy = g.Count(d => d.Estado == "Aprobado" && d.FechaSubida >= today && d.FechaSubida < tomorrow),
                RechazadosHoy = g.Count(d => d.Estado == "Rechazado" && d.FechaSubida >= today && d.FechaSubida < tomorrow),
                AprobadosSemana = g.Count(d => d.Estado == "Aprobado" && d.FechaSubida >= inicioSemana),
                RechazadosSemana = g.Count(d => d.Estado == "Rechazado" && d.FechaSubida >= inicioSemana),
                Total = g.Count()
            })
            .FirstOrDefaultAsync(ct);

        var vm = new AdminDashboardViewModel
        {
            Pendientes = stats?.Pendientes ?? 0,
            AprobadosHoy = stats?.AprobadosHoy ?? 0,
            RechazadosHoy = stats?.RechazadosHoy ?? 0,
            AprobadosSemana = stats?.AprobadosSemana ?? 0,
            RechazadosSemana = stats?.RechazadosSemana ?? 0,
            TotalDocumentos = stats?.Total ?? 0,
        };

        if (User.IsAdministrador())
        {
            vm.TotalUsuariosActivos = await _context.Usuarios.CountAsync(u => u.Activo, ct);
            vm.TotalExpedientesActivos = await _context.Expedientes.CountAsync(e => e.Activo, ct);
            await PopulateAnaliticaAsync(vm, ct);
        }

        return View(vm);
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpGet]
    public async Task<IActionResult> ExportDashboard(CancellationToken ct)
    {
        var bytes = await _dashboardReport.BuildDashboardCsvAsync(ct);
        var fileName = $"dashboard-{DateTime.Now:yyyyMMdd-HHmm}.csv";
        return File(bytes, "text/csv", fileName);
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpGet]
    public async Task<IActionResult> ExportDashboardPdf(CancellationToken ct)
    {
        var bytes = await _dashboardReport.BuildDashboardPdfAsync(ct);
        var fileName = $"dashboard-{DateTime.Now:yyyyMMdd-HHmm}.pdf";
        return File(bytes, "application/pdf", fileName);
    }

    /// <summary>
    /// Carga datos para los gráficos del dashboard: distribución por estado y altas por mes.
    /// Resultado cacheado en la caché distribuida (Redis si está configurado) durante 60s para
    /// no recalcular estas agregaciones en cada visita al panel (Fase 9 – rendimiento).
    /// </summary>
    private async Task PopulateAnaliticaAsync(AdminDashboardViewModel vm, CancellationToken ct)
    {
        var cached = await _cache.GetStringAsync(AnaliticaCacheKey, ct);
        if (cached is not null)
        {
            var dto = JsonSerializer.Deserialize<AnaliticaCacheDto>(cached);
            if (dto is not null && dto.MesesLabels.Count > 0)
            {
                vm.EstadosLabels = dto.EstadosLabels;
                vm.EstadosData = dto.EstadosData;
                vm.MesesLabels = dto.MesesLabels;
                vm.MesesData = dto.MesesData;
                return;
            }
        }

        var porEstado = await _context.EstadosExpedientes
            .AsNoTracking()
            .Where(es => es.Activo)
            .OrderBy(es => es.OrdenProceso)
            .Select(es => new
            {
                es.NombreEstado,
                Total = _context.Expedientes.Count(e => e.IdEstado == es.IdEstado)
            })
            .ToListAsync(ct);

        vm.EstadosLabels = porEstado.Select(x => x.NombreEstado).ToList();
        vm.EstadosData = porEstado.Select(x => x.Total).ToList();

        // Últimos 6 meses (incluido el actual).
        var hoy = DateTime.Today;
        var desde = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-5);

        var altas = await _context.Expedientes
            .AsNoTracking()
            .Where(e => e.FechaRegistro >= desde)
            .GroupBy(e => new { e.FechaRegistro.Year, e.FechaRegistro.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Count() })
            .ToListAsync(ct);

        var meses = Enumerable.Range(0, 6)
            .Select(i => desde.AddMonths(i))
            .ToList();

        var cultura = new System.Globalization.CultureInfo("es-ES");
        vm.MesesLabels = meses
            .Select(m => cultura.TextInfo.ToTitleCase(m.ToString("MMM yyyy", cultura)))
            .ToList();
        vm.MesesData = meses
            .Select(m => altas.FirstOrDefault(a => a.Year == m.Year && a.Month == m.Month)?.Total ?? 0)
            .ToList();

        var toCache = new AnaliticaCacheDto
        {
            EstadosLabels = vm.EstadosLabels,
            EstadosData = vm.EstadosData,
            MesesLabels = vm.MesesLabels,
            MesesData = vm.MesesData,
        };
        await _cache.SetStringAsync(
            AnaliticaCacheKey,
            JsonSerializer.Serialize(toCache),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60) },
            ct);
    }

    /// <summary>DTO serializable para cachear la analítica del dashboard.</summary>
    private sealed class AnaliticaCacheDto
    {
        public List<string> EstadosLabels { get; set; } = new();
        public List<int> EstadosData { get; set; } = new();
        public List<string> MesesLabels { get; set; } = new();
        public List<int> MesesData { get; set; } = new();
    }

    [HttpGet]
    public async Task<IActionResult> DocumentosPendientes(
        string? q = null,
        string? estado = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = ScopeDocumentos()
            .AsNoTracking()
            .Include(d => d.UsuarioEnvia)
            .Include(d => d.TipoDocumento)
            .Include(d => d.TipoExpediente);

        var filtered = (IQueryable<DocumentoPendienteAprobacion>)query;

        if (!string.IsNullOrWhiteSpace(estado))
        {
            filtered = filtered.Where(d => d.Estado == estado);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(d =>
                EF.Functions.Like(d.NumeroExpediente, $"%{term}%") ||
                EF.Functions.Like(d.NombreArchivo, $"%{term}%") ||
                (d.UsuarioEnvia != null && EF.Functions.Like(d.UsuarioEnvia.Correo, $"%{term}%")));
        }

        var ordered = filtered.OrderByDescending(d => d.FechaSubida);
        var paged = await PagedList<DocumentoPendienteAprobacion>.CreateAsync(ordered, page, pageSize, ct);

        // Conteos por estado dentro del scope visible para el usuario.
        var counts = await ScopeDocumentos()
            .GroupBy(d => d.Estado)
            .Select(g => new { Estado = g.Key, Total = g.Count() })
            .ToListAsync(ct);

        int Get(string e) => counts.FirstOrDefault(c => c.Estado == e)?.Total ?? 0;

        var vm = new DocumentosPendientesViewModel
        {
            Documentos = paged,
            Busqueda = q,
            Estado = estado,
            CountPendiente = Get("Pendiente"),
            CountAprobado = Get("Aprobado"),
            CountRechazado = Get("Rechazado"),
        };

        return View(vm);
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpPost]
    public async Task<IActionResult> Aprobar(int id, CancellationToken ct)
    {
        var item = await _context.DocumentosPendientesAprobacion.FindAsync(new object?[] { id }, ct);
        if (item == null) return NotFound();

        item.Estado = "Aprobado";
        await _context.SaveChangesAsync(ct);
        await _audit.LogAsync(CurrentUser.GetIdOrNull(User), item.IdExpediente,
            $"Documento aprobado: {item.NombreArchivo}", ct);

        await _notifications.NotificarDocumentoEstadoAsync(
            item.IdUsuarioEnvia, "Aprobado", item.NombreArchivo, item.IdExpediente, ct);
        await _notifications.ActualizarAlertasAdminsAsync(ct);

        TempData["AdminMsg"] = "Documento aprobado.";
        return RedirectToAction(nameof(DocumentosPendientes));
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpPost]
    public async Task<IActionResult> Rechazar(int id, string? observacionInterna, CancellationToken ct)
    {
        var item = await _context.DocumentosPendientesAprobacion.FindAsync(new object?[] { id }, ct);
        if (item == null) return NotFound();

        item.Estado = "Rechazado";
        item.ObservacionesInternas = string.IsNullOrWhiteSpace(observacionInterna) ? null : observacionInterna.Trim();
        await _context.SaveChangesAsync(ct);
        await _audit.LogAsync(CurrentUser.GetIdOrNull(User), item.IdExpediente,
            $"Documento rechazado: {item.NombreArchivo}", ct);

        await _notifications.NotificarDocumentoEstadoAsync(
            item.IdUsuarioEnvia, "Rechazado", item.NombreArchivo, item.IdExpediente, ct);
        await _notifications.ActualizarAlertasAdminsAsync(ct);

        TempData["AdminMsg"] = "Documento rechazado.";
        return RedirectToAction(nameof(DocumentosPendientes));
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpPost]
    public async Task<IActionResult> AprobarBulk(int[] ids, CancellationToken ct)
    {
        if (ids is null || ids.Length == 0)
        {
            TempData["AdminMsg"] = "No se seleccionaron documentos.";
            return RedirectToAction(nameof(DocumentosPendientes));
        }

        var docs = await _context.DocumentosPendientesAprobacion
            .Where(d => ids.Contains(d.IdDocumentoPendiente) && d.Estado == "Pendiente")
            .ToListAsync(ct);

        foreach (var d in docs)
        {
            d.Estado = "Aprobado";
        }

        if (docs.Count > 0)
        {
            await _context.SaveChangesAsync(ct);
            var actor = CurrentUser.GetIdOrNull(User);
            foreach (var d in docs)
            {
                await _audit.LogAsync(actor, d.IdExpediente, $"Documento aprobado (lote): {d.NombreArchivo}", ct);
            }
        }

        TempData["AdminMsg"] = $"{docs.Count} documento(s) aprobados.";
        return RedirectToAction(nameof(DocumentosPendientes));
    }

    [Authorize(Policy = Policies.SoloAdmin)]
    [HttpPost]
    public async Task<IActionResult> EliminarDocumento(int id, CancellationToken ct)
    {
        var item = await _context.DocumentosPendientesAprobacion.FindAsync(new object?[] { id }, ct);
        if (item == null) return NotFound();

        TryDeletePhysicalFile(item.RutaArchivo);

        _context.DocumentosPendientesAprobacion.Remove(item);
        await _context.SaveChangesAsync(ct);

        await _audit.LogAsync(CurrentUser.GetIdOrNull(User), item.IdExpediente,
            $"Documento eliminado: {item.NombreArchivo}", ct);

        TempData["AdminMsg"] = "Documento eliminado correctamente.";
        return RedirectToAction(nameof(DocumentosPendientes));
    }

    private IQueryable<DocumentoPendienteAprobacion> ScopeDocumentos()
    {
        var query = _context.DocumentosPendientesAprobacion.AsQueryable();

        if (!User.IsAdministrador() && CurrentUser.TryGetId(User, out var userId))
        {
            query = query.Where(d => d.IdUsuarioEnvia == userId);
        }

        return query;
    }

    private void TryDeletePhysicalFile(string? rutaArchivo)
    {
        if (string.IsNullOrWhiteSpace(rutaArchivo)) return;

        var normalized = rutaArchivo.Trim().TrimStart('/').Replace('/', Path.DirectorySeparatorChar);

        var candidates = new List<string>
        {
            Path.Combine(_env.ContentRootPath, "App_Data", normalized),
        };

        if (!string.IsNullOrEmpty(_env.WebRootPath))
        {
            candidates.Add(Path.Combine(_env.WebRootPath, normalized));
        }

        foreach (var fullPath in candidates)
        {
            try
            {
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                    return;
                }
            }
            catch
            {
                // Continuar con otras rutas posibles; el registro igual se elimina de BD.
            }
        }
    }
}
