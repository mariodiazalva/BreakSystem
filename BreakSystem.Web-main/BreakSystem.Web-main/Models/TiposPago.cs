using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class TiposPago
{
    public int IdTipoPago { get; set; }

    public string Nombre { get; set; } = null!;

    public bool EsUnicoPorExpediente { get; set; }

    public virtual ICollection<Pago> Pagos { get; set; } = new List<Pago>();
}
