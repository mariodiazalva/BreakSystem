using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Ai;
using BreakSystem.Web.Services.Ai.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers;

[Authorize]
[Route("api/[controller]")]
public class AiController : Controller
{
    private readonly IOcrService _ocr;
    private readonly IDocumentAiService _documentAi;
    private readonly LocalDocumentAiService _localAi;
    private readonly IJarvisAiClient _jarvisAi;
    private readonly IRequirementValidator _requirementValidator;
    private readonly IObservationGenerator _observationGenerator;
    private readonly FileValidationService _fileValidator;
    private readonly ApplicationDbContext _db;

    public AiController(
        IOcrService ocr,
        IDocumentAiService documentAi,
        LocalDocumentAiService localAi,
        IJarvisAiClient jarvisAi,
        IRequirementValidator requirementValidator,
        IObservationGenerator observationGenerator,
        FileValidationService fileValidator,
        ApplicationDbContext db)
    {
        _ocr = ocr;
        _documentAi = documentAi;
        _localAi = localAi;
        _jarvisAi = jarvisAi;
        _requirementValidator = requirementValidator;
        _observationGenerator = observationGenerator;
        _fileValidator = fileValidator;
        _db = db;
    }

    [HttpPost("ocr/extract")]
    [IgnoreAntiforgeryToken]
    [RequestSizeLimit(FileValidationService.MaxUploadBytes)]
    public async Task<IActionResult> ExtractOcr(
        IFormFile archivo,
        string? tipoDocumento = null,
        CancellationToken ct = default)
    {
        var validation = _fileValidator.Validate(archivo);
        if (!validation.IsValid)
        {
            return BadRequest(new OcrExtractResultDto { Exito = false, Error = validation.Error });
        }

        await using var stream = archivo!.OpenReadStream();
        var result = await _ocr.ExtractDataAsync(stream, archivo.FileName, tipoDocumento, ct);
        return result.Exito ? Ok(result) : BadRequest(result);
    }

    [HttpPost("documentos/analizar")]
    [IgnoreAntiforgeryToken]
    [RequestSizeLimit(FileValidationService.MaxUploadBytes)]
    public async Task<IActionResult> AnalizarDocumento(
        IFormFile archivo,
        string? tipoDocumento = null,
        CancellationToken ct = default)
    {
        var validation = _fileValidator.Validate(archivo);
        if (!validation.IsValid)
        {
            return BadRequest(new DocumentoAnalisisDto { Exito = false, Error = validation.Error });
        }

        await using var stream = archivo!.OpenReadStream();
        var ocr = await _ocr.ExtractDataAsync(stream, archivo.FileName, tipoDocumento, ct);
        if (!ocr.Exito)
        {
            return BadRequest(new DocumentoAnalisisDto { Exito = false, Error = ocr.Error });
        }

        var texto = ocr.Datos.TextoCrudo;
        var resumenExterno = await _documentAi.SummarizeAsync(texto, ct);
        var tipoExterno = await _documentAi.ClassifyDocumentTypeAsync(texto, ct);
        var resumen = resumenExterno;
        var tipo = tipoExterno;

        if (string.IsNullOrWhiteSpace(resumen))
        {
            resumen = await _localAi.SummarizeAsync(texto, ct);
        }

        if (string.IsNullOrWhiteSpace(tipo))
        {
            tipo = await _localAi.ClassifyDocumentTypeAsync(texto, ct);
        }

        var secciones = DocumentSummaryFormatter.BuildSecciones(texto);
        if (string.IsNullOrWhiteSpace(resumen) && secciones.Count > 0)
        {
            resumen = DocumentSummaryFormatter.BuildResumenTexto(texto, secciones);
        }

        if (texto.Contains("Informe ejecutivo", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(tipo))
        {
            tipo = "Informe ejecutivo";
        }

        return Ok(new DocumentoAnalisisDto
        {
            Exito = true,
            Resumen = resumen,
            TipoClasificado = tipo ?? ocr.Datos.TipoDocumentoDetectado,
            DatosExtraidos = ocr.Datos,
            UsaProveedorExterno = _documentAi.UsesExternalProvider && !string.IsNullOrWhiteSpace(resumenExterno),
            Secciones = secciones,
        });
    }

    [HttpGet("estado")]
    public IActionResult Estado()
    {
        return Ok(new
        {
            disponible = _documentAi.IsAvailable,
            proveedor = _documentAi is OpenAiDocumentAiService ? "OpenAI" : "Local",
            jarvisOpenAi = _jarvisAi.IsAvailable,
            ocr = true,
            jarvis = true,
        });
    }

    [HttpGet("expedientes/{id:int}/validar-requisitos")]
    public async Task<IActionResult> ValidarRequisitos(int id, CancellationToken ct = default)
    {
        if (!await PuedeAccederExpedienteAsync(id, ct))
        {
            return Forbid();
        }

        var result = await _requirementValidator.ValidateExpedienteAsync(id, ct);
        return Ok(result);
    }

    [HttpPost("observaciones/generar")]
    [IgnoreAntiforgeryToken]
    public IActionResult GenerarObservacion([FromBody] GenerarObservacionRequest request)
    {
        var observacion = _observationGenerator.GenerateObservation(new ObservationContext
        {
            DocumentoFaltante = request.DocumentoFaltante,
            DocumentoVencido = request.DocumentoVencido,
            PagoNoRegistrado = request.PagoNoRegistrado,
            DatosInconsistentes = request.DatosInconsistentes,
        });

        return Ok(new GenerarObservacionResponse { Observacion = observacion });
    }

    [HttpPost("expedientes/{id:int}/observacion-automatica")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> GenerarObservacionExpediente(int id, CancellationToken ct = default)
    {
        if (!await PuedeAccederExpedienteAsync(id, ct))
        {
            return Forbid();
        }

        var validacion = await _requirementValidator.ValidateExpedienteAsync(id, ct);
        var context = new ObservationContext
        {
            DocumentoFaltante = validacion.DocumentosFaltantes.FirstOrDefault(),
            PagoNoRegistrado = validacion.DocumentosFaltantes.Any(d =>
                d.Contains("pago", StringComparison.OrdinalIgnoreCase)),
        };

        var observacion = _observationGenerator.GenerateObservation(context);
        return Ok(new GenerarObservacionResponse { Observacion = observacion });
    }

    private async Task<bool> PuedeAccederExpedienteAsync(int idExpediente, CancellationToken ct)
    {
        var expediente = await _db.Expedientes.AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdExpediente == idExpediente, ct);

        if (expediente is null)
        {
            return false;
        }

        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return false;
        }

        return ExpedienteAccess.CanView(
            expediente,
            userId,
            User.IsAdministrador(),
            User.IsCliente());
    }
}
