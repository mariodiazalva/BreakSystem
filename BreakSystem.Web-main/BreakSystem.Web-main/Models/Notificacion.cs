namespace BreakSystem.Web.Models;

public class Notificacion
{
    public int IdNotificacion { get; set; }

    public int IdUsuario { get; set; }

    public string Titulo { get; set; } = null!;

    public string Mensaje { get; set; } = null!;

    public string? Enlace { get; set; }

    /// <summary>DocumentoAprobado, DocumentoRechazado, DocumentoPendiente, AudienciaProxima, Sistema</summary>
    public string Tipo { get; set; } = "Sistema";

    public int? ReferenciaId { get; set; }

    public bool Leida { get; set; }

    public DateTime FechaCreacion { get; set; }

    public virtual Usuario Usuario { get; set; } = null!;
}
