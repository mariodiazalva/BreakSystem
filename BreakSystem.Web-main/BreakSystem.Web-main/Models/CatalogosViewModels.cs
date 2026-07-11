using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class CatalogosIndexViewModel
{
    public string Tab { get; set; } = "estados";

    public List<EstadosExpediente> Estados { get; set; } = [];

    public List<TiposDocumento> TiposDocumento { get; set; } = [];

    public List<TiposPago> TiposPago { get; set; } = [];

    public List<TipoExpediente> TiposExpediente { get; set; } = [];
}

public class CatalogoEstadoViewModel
{
    public int IdEstado { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Nombre del estado")]
    public string NombreEstado { get; set; } = string.Empty;

    [Display(Name = "Orden en el flujo")]
    [Range(1, 99)]
    public int OrdenProceso { get; set; } = 1;

    [Display(Name = "Activo")]
    public bool Activo { get; set; } = true;
}

public class CatalogoTipoDocumentoViewModel
{
    public int IdTipoDocumento { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Obligatorio")]
    public bool EsObligatorio { get; set; }

    [Display(Name = "Activo")]
    public bool Activo { get; set; } = true;
}

public class CatalogoTipoPagoViewModel
{
    public int IdTipoPago { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Único por expediente")]
    public bool EsUnicoPorExpediente { get; set; } = true;
}

public class CatalogoTipoExpedienteViewModel
{
    public int IdTipoExpediente { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Activo")]
    public bool Activo { get; set; } = true;
}

public class AuditoriaIndexViewModel
{
    public string? Q { get; set; }

    public string? Modulo { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;

    public int TotalCount { get; set; }

    public List<AuditoriaItemDto> Items { get; set; } = [];
}

public class AuditoriaItemDto
{
    public DateTime Fecha { get; set; }

    public string Modulo { get; set; } = string.Empty;

    public string Accion { get; set; } = string.Empty;

    public string? Detalle { get; set; }

    public string? UsuarioNombre { get; set; }

    public string? ExpedienteCodigo { get; set; }

    public string? IpAddress { get; set; }
}
