using System.Globalization;
using System.Text;
using BreakSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Ai;

public sealed class PagoInsightService : IPagoInsightService
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    private readonly ApplicationDbContext _db;

    public PagoInsightService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PagoInsightsDto> GenerateAsync(int userId, bool isAdmin, CancellationToken ct = default)
    {
        var result = new PagoInsightsDto();

        // Universo visible: administradores ven todo; el resto, solo sus expedientes.
        var pagosQuery = _db.Pagos.AsNoTracking().Where(p => p.Activo);
        var expedientesQuery = _db.Expedientes.AsNoTracking().Where(e => e.Activo);

        if (!isAdmin)
        {
            pagosQuery = pagosQuery.Where(p => p.IdExpedienteNavigation.IdUsuarioCreador == userId);
            expedientesQuery = expedientesQuery.Where(e => e.IdUsuarioCreador == userId);
        }

        var pagos = await pagosQuery
            .Select(p => new
            {
                p.IdPago,
                p.IdExpediente,
                p.Monto,
                p.CodigoVoucher,
                p.FechaPago,
                p.IdTipoPago,
                TipoNombre = p.IdTipoPagoNavigation.Nombre,
                CodigoExpediente = p.IdExpedienteNavigation.CodigoExpediente,
            })
            .ToListAsync(ct);

        // ── Expedientes activos sin ningún pago registrado ───────────────────
        var sinPago = await expedientesQuery
            .Where(e => !e.Pagos.Any(p => p.Activo))
            .OrderByDescending(e => e.FechaRegistro)
            .Select(e => new { e.IdExpediente, e.CodigoExpediente })
            .ToListAsync(ct);

        if (sinPago.Count > 0)
        {
            var ejemplos = string.Join(", ", sinPago.Take(3).Select(e => e.CodigoExpediente));
            result.Alertas.Add(new PagoAlertaDto
            {
                Severidad = "alta",
                Titulo = $"{sinPago.Count} expediente(s) sin pagos registrados",
                Detalle = sinPago.Count <= 3
                    ? $"Los expedientes {ejemplos} no tienen ningún pago activo. Verifique si corresponde registrar la tasa o los honorarios."
                    : $"Entre ellos: {ejemplos}. Verifique si corresponde registrar la tasa o los honorarios.",
                Enlace = sinPago.Count == 1 ? $"/Expedientes/Details/{sinPago[0].IdExpediente}" : "/Expedientes",
            });
        }

        // ── Vouchers duplicados (mismo código en más de un pago activo) ──────
        var duplicados = pagos
            .GroupBy(p => p.CodigoVoucher.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        foreach (var grupo in duplicados.Take(5))
        {
            var exps = string.Join(", ", grupo.Select(p => p.CodigoExpediente).Distinct());
            result.Alertas.Add(new PagoAlertaDto
            {
                Severidad = "alta",
                Titulo = $"Voucher «{grupo.Key}» repetido en {grupo.Count()} pagos",
                Detalle = $"El mismo código de operación aparece en: {exps}. Podría tratarse de un registro duplicado o un error de digitación.",
            });
        }

        // ── Montos atípicos por tipo de pago (desviación fuerte del promedio) ─
        foreach (var grupoTipo in pagos.GroupBy(p => p.IdTipoPago))
        {
            if (grupoTipo.Count() < 4)
            {
                continue; // muestra insuficiente para hablar de "atípico"
            }

            var promedio = grupoTipo.Average(p => p.Monto);
            if (promedio <= 0)
            {
                continue;
            }

            foreach (var p in grupoTipo.Where(p => p.Monto > promedio * 3m || p.Monto < promedio / 3m).Take(3))
            {
                var direccion = p.Monto > promedio ? "muy por encima" : "muy por debajo";
                result.Alertas.Add(new PagoAlertaDto
                {
                    Severidad = "media",
                    Titulo = $"Monto atípico en {p.CodigoExpediente}",
                    Detalle = $"El pago de S/ {p.Monto:N2} ({p.TipoNombre}, voucher {p.CodigoVoucher}) está {direccion} " +
                              $"del promedio del sistema para ese concepto (S/ {promedio:N2}). Conviene verificar el comprobante.",
                    Enlace = $"/Expedientes/Details/{p.IdExpediente}",
                });
            }
        }

        // ── Tendencia: recaudación de los últimos 6 meses ────────────────────
        var inicioVentana = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5);
        for (var i = 0; i < 6; i++)
        {
            var mesInicio = inicioVentana.AddMonths(i);
            var mesFin = mesInicio.AddMonths(1);
            var delMes = pagos.Where(p => p.FechaPago >= mesInicio && p.FechaPago < mesFin).ToList();

            result.Tendencia.Add(new PagoTendenciaMesDto
            {
                Mes = Es.TextInfo.ToTitleCase(mesInicio.ToString("MMM yyyy", Es)),
                Total = delMes.Sum(p => p.Monto),
                Cantidad = delMes.Count,
            });
        }

        // ── Resumen ejecutivo en lenguaje natural ────────────────────────────
        result.Resumen = ConstruirResumen(
            totalPagos: pagos.Count,
            totalMonto: pagos.Sum(p => p.Monto),
            mesActual: result.Tendencia[^1],
            mesAnterior: result.Tendencia[^2],
            alertasAltas: result.Alertas.Count(a => a.Severidad == "alta"),
            expedientesSinPago: sinPago.Count);

        if (result.Alertas.Count == 0)
        {
            result.Alertas.Add(new PagoAlertaDto
            {
                Severidad = "info",
                Titulo = "Sin observaciones",
                Detalle = "No se detectaron vouchers duplicados, montos atípicos ni expedientes activos sin pagos. El registro se encuentra al día.",
            });
        }

        return result;
    }

    private static string ConstruirResumen(
        int totalPagos,
        decimal totalMonto,
        PagoTendenciaMesDto mesActual,
        PagoTendenciaMesDto mesAnterior,
        int alertasAltas,
        int expedientesSinPago)
    {
        if (totalPagos == 0)
        {
            return "Aún no hay pagos activos registrados en su ámbito. Cuando registre pagos, este panel mostrará la evolución de la recaudación y posibles inconsistencias.";
        }

        var sb = new StringBuilder();
        sb.Append($"Se registran {totalPagos} pago(s) activo(s) por un total de S/ {totalMonto:N2}. ");
        sb.Append($"En {mesActual.Mes} se recaudó S/ {mesActual.Total:N2} con {mesActual.Cantidad} pago(s)");

        if (mesAnterior.Total > 0)
        {
            var variacion = (mesActual.Total - mesAnterior.Total) / mesAnterior.Total * 100m;
            var tendencia = variacion >= 0 ? "un incremento" : "una disminución";
            sb.Append($", lo que representa {tendencia} de {Math.Abs(variacion):N0} % frente a {mesAnterior.Mes}. ");
        }
        else
        {
            sb.Append(". ");
        }

        if (alertasAltas > 0)
        {
            sb.Append($"Se detectaron {alertasAltas} alerta(s) de prioridad alta que requieren revisión. ");
        }

        if (expedientesSinPago > 0)
        {
            sb.Append($"Hay {expedientesSinPago} expediente(s) activo(s) sin pagos: priorice su regularización para evitar observaciones en el trámite.");
        }
        else if (alertasAltas == 0)
        {
            sb.Append("La cobranza se encuentra al día y sin inconsistencias relevantes.");
        }

        return sb.ToString().TrimEnd();
    }
}
