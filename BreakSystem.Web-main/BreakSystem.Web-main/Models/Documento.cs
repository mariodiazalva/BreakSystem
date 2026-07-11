using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class Documento
{
    public int IdDocumento { get; set; }

    public string NombreArchivo { get; set; } = null!;

    public string RutaArchivo { get; set; } = null!;

    public DateTime FechaCarga { get; set; }

    public int IdTipoDocumento { get; set; }

    public int IdExpediente { get; set; }

    public bool Activo { get; set; }

    public virtual Expediente IdExpedienteNavigation { get; set; } = null!;

    public virtual TiposDocumento IdTipoDocumentoNavigation { get; set; } = null!;
}
