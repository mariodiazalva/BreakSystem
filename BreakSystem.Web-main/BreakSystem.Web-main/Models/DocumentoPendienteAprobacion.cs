using System;
using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class DocumentoPendienteAprobacion
{
    public int IdDocumentoPendiente { get; set; }

    [Required]
    public int IdExpediente { get; set; }

    [Required]
    public int IdTipoDocumento { get; set; }

    [Required]
    public int IdTipoExpediente { get; set; }

    [Required]
    public string NumeroExpediente { get; set; } = string.Empty;

    public string? ObservacionesUsuario { get; set; }

    public string? ObservacionesInternas { get; set; }

    [Required]
    public string NombreArchivo { get; set; } = string.Empty;

    [Required]
    public string RutaArchivo { get; set; } = string.Empty;

    [Required]
    public string UrlArchivo { get; set; } = string.Empty;

    public DateTime FechaSubida { get; set; }

    [Required]
    public string Estado { get; set; } = "Pendiente"; // Pendiente | En revisión | Aprobado | Rechazado

    public int IdUsuarioEnvia { get; set; }

    public virtual Expediente? Expediente { get; set; }

    public virtual Usuario? UsuarioEnvia { get; set; }

    public virtual TiposDocumento? TipoDocumento { get; set; }

    public virtual TipoExpediente? TipoExpediente { get; set; }
}

