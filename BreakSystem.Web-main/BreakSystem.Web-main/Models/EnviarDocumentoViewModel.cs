using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BreakSystem.Web.Models;

public class EnviarDocumentoViewModel
{
    [Required]
    [Display(Name = "Expediente")]
    public int IdExpediente { get; set; }

    [Required]
    [Display(Name = "Tipo de expediente")]
    public int IdTipoExpediente { get; set; }

    [Required]
    [Display(Name = "Tipo de documento")]
    public int IdTipoDocumento { get; set; }

    [Required]
    [Display(Name = "Número de expediente")]
    [StringLength(50)]
    public string NumeroExpediente { get; set; } = string.Empty;

    [Display(Name = "Observaciones")]
    [StringLength(800)]
    public string? Observaciones { get; set; }

    [Required(ErrorMessage = "Seleccione un archivo.")]
    [Display(Name = "Archivo")]
    public IFormFile Archivo { get; set; } = default!;
}

