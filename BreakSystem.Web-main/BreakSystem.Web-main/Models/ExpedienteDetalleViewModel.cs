using System.ComponentModel.DataAnnotations;
using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Models;

public class ExpedienteDetalleViewModel
{
    public Expediente Expediente { get; set; } = null!;

    public string CreadorNombre { get; set; } = string.Empty;

    public string CreadorCorreo { get; set; } = string.Empty;

    public List<HistorialTimelineItemDto> Historial { get; set; } = [];

    public List<DocumentoDelExpedienteDto> DocumentosEnTramite { get; set; } = [];

    public List<Conyuge> Conyuges { get; set; } = [];

    public List<Pago> Pagos { get; set; } = [];

    public bool CanGestionar { get; set; }

    /// <summary>Resultado de la validación inteligente de requisitos (renderizado en servidor).</summary>
    public RequirementValidationDto? ValidacionRequisitos { get; set; }

    /// <summary>Modelo enlazado al formulario de alta de cónyuge (solo cuando <see cref="CanGestionar"/>).</summary>
    public AgregarConyugeViewModel FormConyuge { get; set; } = new();

    /// <summary>Modelo enlazado al formulario de registro de pago.</summary>
    public RegistrarPagoViewModel FormPago { get; set; } = new();
}

public sealed class HistorialTimelineItemDto
{
    public DateTime Fecha { get; set; }

    public string Accion { get; set; } = string.Empty;

    public string UsuarioNombre { get; set; } = string.Empty;

    public string? UsuarioCorreo { get; set; }
}

public sealed class DocumentoDelExpedienteDto
{
    public int IdDocumentoPendiente { get; set; }

    public string NombreArchivo { get; set; } = string.Empty;

    public string Estado { get; set; } = string.Empty;

    public DateTime FechaSubida { get; set; }

    public string? TipoDocumentoNombre { get; set; }

    public string? EnviadoPorCorreo { get; set; }

    public int IdUsuarioEnvia { get; set; }

    public int IdTipoDocumento { get; set; }

    /// <summary>Número de versión del documento (0 si no hay registro de versionado).</summary>
    public int Version { get; set; }
}

public class AgregarConyugeViewModel
{
    [Required]
    public int IdExpediente { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [Display(Name = "Nombres y apellidos")]
    [StringLength(150)]
    public string Nombres { get; set; } = string.Empty;

    [Required(ErrorMessage = "El DNI es obligatorio.")]
    [Display(Name = "DNI")]
    [StringLength(8, MinimumLength = 8, ErrorMessage = "El DNI debe tener 8 dígitos.")]
    [RegularExpression(@"^\d{8}$", ErrorMessage = "Solo dígitos, 8 caracteres.")]
    public string Dni { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Fecha de nacimiento")]
    public DateOnly FechaNacimiento { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(-30));

    [Required(ErrorMessage = "La dirección es obligatoria.")]
    [Display(Name = "Dirección")]
    [StringLength(200)]
    public string Direccion { get; set; } = string.Empty;

    [Display(Name = "Correo electrónico")]
    [EmailAddress(ErrorMessage = "Correo no válido.")]
    [StringLength(100)]
    public string? Correo { get; set; }
}

public class RegistrarPagoViewModel
{
    [Required]
    public int IdExpediente { get; set; }

    [Required(ErrorMessage = "Seleccione el tipo de pago.")]
    [Display(Name = "Tipo de pago")]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el tipo de pago.")]
    public int IdTipoPago { get; set; }

    [Required]
    [Range(0.01, 999999.99)]
    [Display(Name = "Monto (S/)")]
    public decimal Monto { get; set; }

    [Required(ErrorMessage = "Indique un código de operación o voucher.")]
    [Display(Name = "Código / voucher")]
    [StringLength(50)]
    public string CodigoVoucher { get; set; } = string.Empty;
}
