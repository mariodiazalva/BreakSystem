using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class EditarExpedienteViewModel
{
    [Required]
    public int IdExpediente { get; set; }

    [Display(Name = "Número de expediente")]
    public string CodigoExpediente { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Tipo de expediente")]
    public int IdTipoExpediente { get; set; }

    [Display(Name = "Descripción")]
    [StringLength(800)]
    public string? Descripcion { get; set; }

    [Required]
    [Display(Name = "Estado")]
    public int IdEstado { get; set; }

    [Display(Name = "Fecha de creación")]
    public DateTime FechaRegistro { get; set; }

    [Display(Name = "Cliente asignado (portal)")]
    public int? IdUsuarioCliente { get; set; }
}

