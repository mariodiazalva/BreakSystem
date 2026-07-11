using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class Conyuge
{
    public int IdConyuge { get; set; }

    public string Nombres { get; set; } = null!;

    public string Dni { get; set; } = null!;

    public DateOnly FechaNacimiento { get; set; }

    public string Direccion { get; set; } = null!;

    public string? Correo { get; set; }

    public int IdExpediente { get; set; }

    public bool Activo { get; set; }

    public virtual Expediente IdExpedienteNavigation { get; set; } = null!;
}
