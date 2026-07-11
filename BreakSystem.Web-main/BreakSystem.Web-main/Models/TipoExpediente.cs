using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public class TipoExpediente
{
    public int IdTipoExpediente { get; set; }

    public string Nombre { get; set; } = null!;

    public bool Activo { get; set; } = true;

    public virtual ICollection<DocumentoPendienteAprobacion> DocumentosPendientes { get; set; } = new List<DocumentoPendienteAprobacion>();

    public virtual ICollection<Expediente> Expedientes { get; set; } = new List<Expediente>();
}

