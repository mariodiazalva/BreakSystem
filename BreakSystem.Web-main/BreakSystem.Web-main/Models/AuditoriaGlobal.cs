namespace BreakSystem.Web.Models;

/// <summary>Registro de auditoría del sistema (no requiere expediente obligatorio).</summary>
public class AuditoriaGlobal
{
    public int IdAuditoria { get; set; }

    public int? IdUsuario { get; set; }

    public int? IdExpediente { get; set; }

    public string Modulo { get; set; } = "Sistema";

    public string Accion { get; set; } = null!;

    public string? Detalle { get; set; }

    public string? IpAddress { get; set; }

    public DateTime Fecha { get; set; }

    public virtual Usuario? IdUsuarioNavigation { get; set; }

    public virtual Expediente? IdExpedienteNavigation { get; set; }
}
