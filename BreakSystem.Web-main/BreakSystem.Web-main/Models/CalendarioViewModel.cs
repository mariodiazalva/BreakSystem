using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class CalendarioViewModel
{
    public int Anio { get; set; }

    public int Mes { get; set; }

    public string MesNombre { get; set; } = string.Empty;

    public IReadOnlyList<CalendarioEventoDto> Eventos { get; set; } = Array.Empty<CalendarioEventoDto>();

    public CrearEventoCalendarioViewModel NuevoEvento { get; set; } = new();
}

public class CalendarioEventoDto
{
    public string Id { get; set; } = string.Empty;

    public DateTime Fecha { get; set; }

    public string Titulo { get; set; } = string.Empty;

    public string? Descripcion { get; set; }

    public string Tipo { get; set; } = string.Empty;

    public string Color { get; set; } = "#2563eb";

    public int? IdExpediente { get; set; }

    public string? CodigoExpediente { get; set; }

    public bool EsPersonal { get; set; }

    public int? IdEvento { get; set; }
}

public class CrearEventoCalendarioViewModel
{
    [Required(ErrorMessage = "Indique un título.")]
    [StringLength(120)]
    [Display(Name = "Título")]
    public string Titulo { get; set; } = string.Empty;

    [StringLength(400)]
    [Display(Name = "Descripción")]
    public string? Descripcion { get; set; }

    [Required(ErrorMessage = "Indique la fecha.")]
    [Display(Name = "Fecha")]
    [DataType(DataType.Date)]
    public DateTime? Fecha { get; set; }

    [Display(Name = "Hora (opcional)")]
    [DataType(DataType.Time)]
    public TimeSpan? Hora { get; set; }

    [Display(Name = "Tipo")]
    public string Tipo { get; set; } = "Recordatorio";

    [Display(Name = "Color")]
    [RegularExpression(@"^#[0-9A-Fa-f]{6}$", ErrorMessage = "Seleccione un color válido.")]
    public string Color { get; set; } = "#7c3aed";

    [Display(Name = "Expediente relacionado")]
    public int? IdExpediente { get; set; }
}

public class EditarEventoCalendarioViewModel : CrearEventoCalendarioViewModel
{
    [Required]
    public int IdEvento { get; set; }
}

public class NotificacionResumenDto
{
    public int NoLeidas { get; set; }

    public IReadOnlyList<NotificacionItemDto> Items { get; set; } = Array.Empty<NotificacionItemDto>();
}

public class NotificacionItemDto
{
    public int Id { get; set; }

    public string Titulo { get; set; } = string.Empty;

    public string Mensaje { get; set; } = string.Empty;

    public string? Enlace { get; set; }

    public string Tipo { get; set; } = string.Empty;

    public bool Leida { get; set; }

    public DateTime FechaCreacion { get; set; }

    public string TiempoRelativo { get; set; } = string.Empty;
}
