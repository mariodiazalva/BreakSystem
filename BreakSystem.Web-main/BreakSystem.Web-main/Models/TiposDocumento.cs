using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class TiposDocumento
{
    public int IdTipoDocumento { get; set; }

    public string Nombre { get; set; } = null!;

    public bool EsObligatorio { get; set; }

    public bool Activo { get; set; }

    public virtual ICollection<Documento> Documentos { get; set; } = new List<Documento>();
}
