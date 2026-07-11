using BreakSystem.Web.Data;
using BreakSystem.Web.Services.Ai.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Ai;

public sealed class RequirementValidator : IRequirementValidator
{
    private static readonly string[] RequisitosDocumentales =
    [
        "Solicitud",
        "DNI de cónyuges",
        "Acta de matrimonio",
        "Declaración jurada",
        "Comprobante de pago",
    ];

    private readonly ApplicationDbContext _db;

    public RequirementValidator(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<RequirementValidationDto> ValidateExpedienteAsync(int idExpediente, CancellationToken ct = default)
    {
        var expedienteExiste = await _db.Expedientes
            .AsNoTracking()
            .AnyAsync(e => e.IdExpediente == idExpediente, ct);

        if (!expedienteExiste)
        {
            return new RequirementValidationDto
            {
                Completo = false,
                Estado = "Incompleto",
                Mensaje = "Expediente no encontrado.",
            };
        }

        var tiposPresentes = await _db.DocumentosPendientesAprobacion
            .AsNoTracking()
            .Where(d => d.IdExpediente == idExpediente
                        && d.Estado != "Rechazado")
            .Join(_db.TiposDocumentos.AsNoTracking(),
                d => d.IdTipoDocumento,
                t => t.IdTipoDocumento,
                (_, t) => t.Nombre)
            .Distinct()
            .ToListAsync(ct);

        var documentosAprobados = await _db.Documentos
            .AsNoTracking()
            .Where(d => d.IdExpediente == idExpediente && d.Activo)
            .Join(_db.TiposDocumentos.AsNoTracking(),
                d => d.IdTipoDocumento,
                t => t.IdTipoDocumento,
                (_, t) => t.Nombre)
            .Distinct()
            .ToListAsync(ct);

        var encontrados = tiposPresentes
            .Concat(documentosAprobados)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n)
            .ToList();

        var tienePago = await _db.Pagos
            .AsNoTracking()
            .AnyAsync(p => p.IdExpediente == idExpediente && p.Activo, ct);

        if (tienePago && !encontrados.Contains("Comprobante de pago", StringComparer.OrdinalIgnoreCase))
        {
            encontrados.Add("Comprobante de pago");
            encontrados = encontrados.OrderBy(n => n).ToList();
        }

        var faltantes = RequisitosDocumentales
            .Where(r => !CumpleRequisito(r, encontrados, tienePago))
            .ToList();

        var completo = faltantes.Count == 0;
        var mensaje = completo
            ? "Expediente completo. Contiene todos los documentos obligatorios."
            : $"Expediente incompleto. Falta adjuntar {faltantes[0]}.";

        return new RequirementValidationDto
        {
            Completo = completo,
            Estado = completo ? "Completo" : "Incompleto",
            DocumentosEncontrados = encontrados,
            DocumentosFaltantes = faltantes,
            Mensaje = mensaje,
        };
    }

    private static bool CumpleRequisito(string requisito, IReadOnlyList<string> encontrados, bool tienePago)
    {
        if (requisito.Equals("Comprobante de pago", StringComparison.OrdinalIgnoreCase))
        {
            return tienePago
                   || encontrados.Any(e => e.Contains("comprobante", StringComparison.OrdinalIgnoreCase)
                                           || e.Contains("pago", StringComparison.OrdinalIgnoreCase));
        }

        return encontrados.Any(e => e.Equals(requisito, StringComparison.OrdinalIgnoreCase)
                                    || e.Contains(requisito, StringComparison.OrdinalIgnoreCase));
    }
}
