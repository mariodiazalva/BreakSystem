namespace BreakSystem.Web.Models;

/// <summary>Evita enviar el mismo recordatorio por correo más de una vez.</summary>
public class RecordatorioEmail
{
    public int IdRecordatorio { get; set; }

    public string Clave { get; set; } = null!;

    public DateTime EnviadoUtc { get; set; }
}
