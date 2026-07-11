using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Ai;
using BreakSystem.Web.Services.Documents;
using BreakSystem.Web.Services.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize]
public class DocumentosController : Controller
{
    private static readonly FileExtensionContentTypeProvider ContentTypeProvider = new();

    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    private readonly FileValidationService _fileValidator;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly IDocumentVersionService _documentVersions;
    private readonly IDocumentAiService _documentAi;
    private readonly IFileStorageService _fileStorage;

    public DocumentosController(
        ApplicationDbContext context,
        IWebHostEnvironment env,
        FileValidationService fileValidator,
        IAuditService audit,
        INotificationService notifications,
        IDocumentVersionService documentVersions,
        IDocumentAiService documentAi,
        IFileStorageService fileStorage)
    {
        _context = context;
        _env = env;
        _fileValidator = fileValidator;
        _audit = audit;
        _notifications = notifications;
        _documentVersions = documentVersions;
        _documentAi = documentAi;
        _fileStorage = fileStorage;
    }

    [HttpGet]
    public async Task<IActionResult> EnviarDocumento(int? idExpediente = null, CancellationToken ct = default)
    {
        await PopulateCombos(selectedExpediente: idExpediente, ct: ct);
        return View(new EnviarDocumentoViewModel { IdExpediente = idExpediente ?? 0 });
    }

    [HttpPost]
    [RequestSizeLimit(FileValidationService.MaxUploadBytes)]
    public async Task<IActionResult> EnviarDocumento(EnviarDocumentoViewModel model, CancellationToken ct)
    {
        await PopulateCombos(model.IdExpediente, model.IdTipoExpediente, model.IdTipoDocumento, ct);

        if (!ModelState.IsValid) return View(model);

        if (model.IdExpediente <= 0)
        {
            ModelState.AddModelError(nameof(EnviarDocumentoViewModel.IdExpediente), "Debe seleccionar un expediente.");
            return View(model);
        }

        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var expediente = await _context.Expedientes
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == model.IdExpediente, ct);

        if (expediente == null)
        {
            ModelState.AddModelError(nameof(EnviarDocumentoViewModel.IdExpediente), "El expediente seleccionado no existe.");
            return View(model);
        }

        var canUpload = ExpedienteAccess.CanManage(expediente, userId, User.IsAdministrador(), User.IsCliente())
            || (User.IsCliente() && expediente.IdUsuarioCliente == userId);
        if (!canUpload)
        {
            return Forbid();
        }

        var validation = _fileValidator.Validate(model.Archivo);
        if (!validation.IsValid)
        {
            ModelState.AddModelError(nameof(EnviarDocumentoViewModel.Archivo), validation.Error!);
            return View(model);
        }

        var (relativeStoragePath, originalName) = await SaveUploadedFileAsync(model.Archivo, ct);

        var entity = new DocumentoPendienteAprobacion
        {
            IdUsuarioEnvia = userId,
            IdExpediente = model.IdExpediente,
            IdTipoExpediente = model.IdTipoExpediente,
            IdTipoDocumento = model.IdTipoDocumento,
            NumeroExpediente = string.IsNullOrWhiteSpace(model.NumeroExpediente)
                ? expediente.CodigoExpediente
                : model.NumeroExpediente.Trim(),
            ObservacionesUsuario = string.IsNullOrWhiteSpace(model.Observaciones) ? null : model.Observaciones.Trim(),
            NombreArchivo = originalName,
            RutaArchivo = relativeStoragePath,
            UrlArchivo = string.Empty, // se completa al instante con el ID temporal post-guardado
            Estado = "Pendiente",
            FechaSubida = DateTime.Now
        };

        _context.DocumentosPendientesAprobacion.Add(entity);
        await _context.SaveChangesAsync(ct);

        await _documentVersions.RecordVersionAsync(new DocumentVersionRecordRequest(
            entity.IdExpediente,
            entity.IdTipoDocumento,
            userId,
            entity.NombreArchivo,
            entity.RutaArchivo,
            entity.IdDocumentoPendiente), ct);

        // Sólo si quedó vacío, completamos UrlArchivo en un segundo round-trip.
        // (Permite usar Url.Action con el ID generado; no es crítico para el flujo.)
        var url = Url.Action(nameof(Descargar), "Documentos", new { id = entity.IdDocumentoPendiente });
        if (!string.IsNullOrWhiteSpace(url))
        {
            entity.UrlArchivo = url;
            await _context.SaveChangesAsync(ct);
        }

        await _audit.LogAsync(userId, entity.IdExpediente,
            $"Documento enviado: {entity.NombreArchivo}", ct);

        await _notifications.NotificarDocumentoSubidoAsync(
            userId,
            User.IsAdministrador(),
            entity.IdDocumentoPendiente,
            entity.NombreArchivo,
            entity.NumeroExpediente,
            entity.IdExpediente,
            ct);

        TempData["DocUploadOk"] = "Documento enviado. Quedó en estado Pendiente.";
        return RedirectToAction(nameof(MisDocumentos));
    }

    private async Task<(string RelativePath, string OriginalName)> SaveUploadedFileAsync(
        Microsoft.AspNetCore.Http.IFormFile file,
        CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await _fileStorage.SaveAsync(stream, file.FileName, Path.Combine("private-uploads", "divorcio"), ct);
    }

    [HttpGet]
    public async Task<IActionResult> MisDocumentos(string? estado = null, CancellationToken ct = default)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Forbid();
        }

        var query = _context.DocumentosPendientesAprobacion
            .AsNoTracking()
            .Include(d => d.TipoDocumento)
            .Include(d => d.TipoExpediente)
            .Where(d => d.IdUsuarioEnvia == userId);

        if (!string.IsNullOrWhiteSpace(estado))
        {
            query = query.Where(d => d.Estado == estado);
        }

        var items = await query.OrderByDescending(d => d.FechaSubida).ToListAsync(ct);

        var baseQuery = _context.DocumentosPendientesAprobacion
            .AsNoTracking()
            .Where(d => d.IdUsuarioEnvia == userId);

        var vm = new MisDocumentosViewModel
        {
            Documentos = items,
            EstadoFiltro = estado,
            Total = await baseQuery.CountAsync(ct),
            Pendientes = await baseQuery.CountAsync(d => d.Estado == "Pendiente", ct),
            Aprobados = await baseQuery.CountAsync(d => d.Estado == "Aprobado", ct),
            Rechazados = await baseQuery.CountAsync(d => d.Estado == "Rechazado", ct),
            AiDisponible = _documentAi.IsAvailable,
            UsaOpenAi = _documentAi.UsesExternalProvider,
        };

        return View(vm);
    }

    /// <summary>Historial de versiones de un tipo de documento dentro de un expediente.</summary>
    [HttpGet]
    public async Task<IActionResult> Versiones(int idExpediente, int idTipoDocumento, CancellationToken ct)
    {
        var expediente = await _context.Expedientes
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == idExpediente, ct);

        if (expediente == null) return NotFound();

        var userId = CurrentUser.GetIdOrZero(User);
        if (!ExpedienteAccess.CanView(expediente, userId, User.IsAdministrador(), User.IsCliente()))
        {
            return Forbid();
        }

        var tipoNombre = await _context.TiposDocumentos
            .AsNoTracking()
            .Where(t => t.IdTipoDocumento == idTipoDocumento)
            .Select(t => t.Nombre)
            .FirstOrDefaultAsync(ct) ?? $"Tipo {idTipoDocumento}";

        var versiones = await _documentVersions.GetHistoryAsync(idExpediente, idTipoDocumento, ct);

        var vm = new DocumentoVersionesViewModel
        {
            IdExpediente = idExpediente,
            CodigoExpediente = expediente.CodigoExpediente,
            IdTipoDocumento = idTipoDocumento,
            TipoDocumentoNombre = tipoNombre,
            Versiones = versiones,
            AiDisponible = _documentAi.IsAvailable,
            AiMensaje = _documentAi.IsAvailable
                ? (_documentAi.UsesExternalProvider
                    ? "El asistente con OpenAI puede generar resúmenes y clasificar documentos de este historial."
                    : "El asistente local puede generar resúmenes y clasificar documentos de este historial.")
                : "El asistente de documentos no está disponible en este momento.",
        };

        return View(vm);
    }

    /// <summary>Página informativa del módulo de IA sobre documentos (Fase 6).</summary>
    [HttpGet]
    public IActionResult Asistente()
    {
        ViewBag.AiDisponible = _documentAi.IsAvailable;
        ViewBag.UsaOpenAi = _documentAi.UsesExternalProvider;
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Descargar(int id, CancellationToken ct)
    {
        var doc = await _context.DocumentosPendientesAprobacion
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.IdDocumentoPendiente == id, ct);

        if (doc == null) return NotFound();

        var userId = CurrentUser.GetIdOrZero(User);
        var expediente = await _context.Expedientes.AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == doc.IdExpediente, ct);

        var canDownload = User.IsAdministrador()
            || doc.IdUsuarioEnvia == userId
            || (expediente != null && ExpedienteAccess.CanView(expediente, userId, false, User.IsCliente()));

        if (!canDownload) return Forbid();

        Stream? stream;
        if (doc.RutaArchivo.StartsWith("App_Data/", StringComparison.OrdinalIgnoreCase)
            || doc.RutaArchivo.StartsWith("App_Data\\", StringComparison.OrdinalIgnoreCase))
        {
            stream = await _fileStorage.OpenReadAsync(doc.RutaArchivo, ct);
        }
        else
        {
            var legacyPath = Path.Combine(_env.ContentRootPath, "App_Data",
                doc.RutaArchivo.Replace('/', Path.DirectorySeparatorChar));
            stream = System.IO.File.Exists(legacyPath) ? System.IO.File.OpenRead(legacyPath) : null;
        }

        if (stream is null) return NotFound();

        var contentType = GetContentType(doc.NombreArchivo);
        return File(stream, contentType, fileDownloadName: doc.NombreArchivo);
    }

    private static string GetContentType(string fileName)
    {
        if (!ContentTypeProvider.TryGetContentType(fileName, out var contentType) || string.IsNullOrEmpty(contentType))
        {
            contentType = "application/octet-stream";
        }
        return contentType;
    }

    private async Task PopulateCombos(
        int? selectedExpediente = null,
        int? selectedTipoExpediente = null,
        int? selectedTipoDocumento = null,
        CancellationToken ct = default)
    {
        var userId = CurrentUser.GetIdOrZero(User);

        var expedientesQuery = _context.Expedientes
            .AsNoTracking()
            .Include(e => e.TipoExpediente)
            .OrderByDescending(e => e.FechaRegistro)
            .AsQueryable();

        if (!User.IsAdministrador())
        {
            expedientesQuery = User.IsCliente()
                ? expedientesQuery.Where(e => e.IdUsuarioCliente == userId)
                : expedientesQuery.Where(e => e.IdUsuarioCreador == userId);
        }

        var expedientes = await expedientesQuery
            .Select(e => new
            {
                e.IdExpediente,
                e.CodigoExpediente,
                Tipo = e.TipoExpediente != null ? e.TipoExpediente.Nombre : null
            })
            .ToListAsync(ct);

        var expedientesSelect = expedientes
            .Select(e => new
            {
                e.IdExpediente,
                Texto = string.IsNullOrWhiteSpace(e.Tipo) ? e.CodigoExpediente : $"{e.CodigoExpediente} | {e.Tipo}"
            })
            .ToList();

        var tiposExpediente = await _context.TiposExpediente
            .AsNoTracking()
            .Where(t => t.Activo)
            .OrderBy(t => t.Nombre)
            .Select(t => new { t.IdTipoExpediente, t.Nombre })
            .ToListAsync(ct);

        var tiposDocumento = await _context.TiposDocumentos
            .AsNoTracking()
            .Where(t => t.Activo)
            .OrderBy(t => t.Nombre)
            .Select(t => new { t.IdTipoDocumento, t.Nombre })
            .ToListAsync(ct);

        ViewBag.ExpedientesCount = expedientesSelect.Count;
        ViewBag.Expedientes = selectedExpediente.HasValue
            ? new SelectList(expedientesSelect, "IdExpediente", "Texto", selectedExpediente.Value)
            : new SelectList(expedientesSelect, "IdExpediente", "Texto");

        ViewBag.TiposExpediente = selectedTipoExpediente.HasValue
            ? new SelectList(tiposExpediente, "IdTipoExpediente", "Nombre", selectedTipoExpediente.Value)
            : new SelectList(tiposExpediente, "IdTipoExpediente", "Nombre");

        ViewBag.TiposDocumento = selectedTipoDocumento.HasValue
            ? new SelectList(tiposDocumento, "IdTipoDocumento", "Nombre", selectedTipoDocumento.Value)
            : new SelectList(tiposDocumento, "IdTipoDocumento", "Nombre");
    }
}
