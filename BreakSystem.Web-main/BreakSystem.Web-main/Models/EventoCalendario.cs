namespace BreakSystem.Web.Models;

public class EventoCalendario
{
    public int IdEvento { get; set; }

    public int IdUsuario { get; set; }

    public int? IdExpediente { get; set; }

    public string Titulo { get; set; } = null!;

    public string? Descripcion { get; set; }

    public DateTime FechaInicio { get; set; }

    public DateTime? FechaFin { get; set; }

    /// <summary>Recordatorio, Reunion, Plazo, Otro</summary>
    public string Tipo { get; set; } = "Recordatorio";

    /// <summary>Color hex del evento en el calendario (ej. #7c3aed).</summary>
    public string Color { get; set; } = "#7c3aed";

    public bool Activo { get; set; } = true;

    public virtual Usuario Usuario { get; set; } = null!;

    public virtual Expediente? Expediente { get; set; }
}
