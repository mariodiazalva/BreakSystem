namespace BreakSystem.Web.Services.Ai;

/// <summary>
/// Asistente de IA del módulo de pagos: analiza los pagos visibles para el usuario
/// y produce alertas (cobros faltantes, vouchers duplicados, montos atípicos),
/// la tendencia mensual de recaudación y un resumen ejecutivo en lenguaje natural.
/// </summary>
public interface IPagoInsightService
{
    Task<PagoInsightsDto> GenerateAsync(int userId, bool isAdmin, CancellationToken ct = default);
}

public sealed class PagoInsightsDto
{
    /// <summary>Resumen ejecutivo en lenguaje natural.</summary>
    public string Resumen { get; set; } = string.Empty;

    public List<PagoAlertaDto> Alertas { get; set; } = [];

    /// <summary>Recaudación de los últimos 6 meses (orden cronológico).</summary>
    public List<PagoTendenciaMesDto> Tendencia { get; set; } = [];

    public DateTime GeneradoEn { get; set; } = DateTime.Now;
}

public sealed class PagoAlertaDto
{
    /// <summary>"alta", "media" o "info".</summary>
    public string Severidad { get; set; } = "info";

    public string Titulo { get; set; } = string.Empty;

    public string Detalle { get; set; } = string.Empty;

    /// <summary>Enlace opcional dentro del sistema (p. ej. detalle del expediente).</summary>
    public string? Enlace { get; set; }
}

public sealed class PagoTendenciaMesDto
{
    public string Mes { get; set; } = string.Empty;

    public decimal Total { get; set; }

    public int Cantidad { get; set; }
}
