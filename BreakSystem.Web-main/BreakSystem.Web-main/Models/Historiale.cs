using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class Historiale
{
    public int IdHistorial { get; set; }

    public string Accion { get; set; } = null!;

    public DateTime Fecha { get; set; }

    public int IdUsuario { get; set; }

    public int IdExpediente { get; set; }

    public virtual Expediente IdExpedienteNavigation { get; set; } = null!;

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;
}
