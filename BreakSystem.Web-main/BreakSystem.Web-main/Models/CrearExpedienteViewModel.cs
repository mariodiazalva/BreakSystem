using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class CrearExpedienteViewModel
{
    [Required]
    [Display(Name = "Tipo de expediente")]
    public int IdTipoExpediente { get; set; }

    [Display(Name = "Descripción")]
    [StringLength(800)]
    public string? Descripcion { get; set; }

    [Required]
    [Display(Name = "Estado")]
    public int IdEstado { get; set; }
}

