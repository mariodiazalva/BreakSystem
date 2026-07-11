using System.ComponentModel.DataAnnotations;
using BreakSystem.Web.Services.Ai;

namespace BreakSystem.Web.Models;

/// <summary>
/// Modelo de la página principal del módulo de Pagos: filtros aplicados,
/// tarjetas de resumen y listado paginado.
/// </summary>
public class PagosIndexViewModel
{
    public PagedList<PagoListItemDto> Pagos { get; set; } = PagedList<PagoListItemDto>.Empty(1, 15);

    public string? Busqueda { get; set; }

    public int? TipoPagoId { get; set; }

    public DateTime? Desde { get; set; }

    public DateTime? Hasta { get; set; }

    /// <summary>"activos" (predeterminado), "anulados" o "todos".</summary>
    public string Estado { get; set; } = "activos";

    public PagosResumenDto Resumen { get; set; } = new();

    /// <summary>Análisis del asistente IA de pagos (precargado en servidor).</summary>
    public PagoInsightsDto? Insights { get; set; }

    public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> TiposPagoFiltro { get; set; } = [];
}

/// <summary>Fila del listado de pagos (proyección, sin entidades EF).</summary>
public sealed class PagoListItemDto
{
    public int IdPago { get; set; }

    public int IdExpediente { get; set; }

    public string CodigoExpediente { get; set; } = string.Empty;

    public string TipoPagoNombre { get; set; } = string.Empty;

    public decimal Monto { get; set; }

    public string CodigoVoucher { get; set; } = string.Empty;

    public DateTime FechaPago { get; set; }

    public bool Activo { get; set; }

    public string? ExpedienteEstado { get; set; }

    public bool PuedeGestionar { get; set; }
}

/// <summary>Indicadores que alimentan las tarjetas superiores del módulo.</summary>
public sealed class PagosResumenDto
{
    public decimal TotalRecaudado { get; set; }

    public int TotalPagos { get; set; }

    public decimal MontoMesActual { get; set; }

    public int PagosMesActual { get; set; }

    public decimal TicketPromedio { get; set; }

    public int ExpedientesSinPago { get; set; }
}

/// <summary>Alta de pago desde el módulo global (incluye selección de expediente).</summary>
public class CrearPagoViewModel
{
    [Required(ErrorMessage = "Seleccione el expediente.")]
    [Display(Name = "Expediente")]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el expediente.")]
    public int IdExpediente { get; set; }

    [Required(ErrorMessage = "Seleccione el tipo de pago.")]
    [Display(Name = "Tipo de pago")]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el tipo de pago.")]
    public int IdTipoPago { get; set; }

    [Required(ErrorMessage = "Indique el monto.")]
    [Range(0.01, 999999.99, ErrorMessage = "El monto debe estar entre 0.01 y 999,999.99.")]
    [Display(Name = "Monto (S/)")]
    public decimal Monto { get; set; }

    [Required(ErrorMessage = "Indique un código de operación o voucher.")]
    [Display(Name = "Código / voucher")]
    [StringLength(50)]
    public string CodigoVoucher { get; set; } = string.Empty;

    [Display(Name = "Fecha de pago")]
    [DataType(DataType.Date)]
    public DateTime? FechaPago { get; set; }
}

/// <summary>Edición de un pago existente (monto, voucher y fecha).</summary>
public class EditarPagoViewModel
{
    [Required]
    public int IdPago { get; set; }

    public string CodigoExpediente { get; set; } = string.Empty;

    public string TipoPagoNombre { get; set; } = string.Empty;

    public bool Activo { get; set; }

    [Required(ErrorMessage = "Indique el monto.")]
    [Range(0.01, 999999.99, ErrorMessage = "El monto debe estar entre 0.01 y 999,999.99.")]
    [Display(Name = "Monto (S/)")]
    public decimal Monto { get; set; }

    [Required(ErrorMessage = "Indique un código de operación o voucher.")]
    [Display(Name = "Código / voucher")]
    [StringLength(50)]
    public string CodigoVoucher { get; set; } = string.Empty;

    [Required(ErrorMessage = "Indique la fecha de pago.")]
    [Display(Name = "Fecha de pago")]
    [DataType(DataType.Date)]
    public DateTime FechaPago { get; set; }
}
