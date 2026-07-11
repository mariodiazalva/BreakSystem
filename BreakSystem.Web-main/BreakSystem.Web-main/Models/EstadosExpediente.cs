using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class EstadosExpediente
{
    public int IdEstado { get; set; }

    public string NombreEstado { get; set; } = null!;

    public int OrdenProceso { get; set; }

    public bool Activo { get; set; }

    public virtual ICollection<Expediente> Expedientes { get; set; } = new List<Expediente>();
}
