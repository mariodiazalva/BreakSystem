using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class Pago
{
    public int IdPago { get; set; }

    public decimal Monto { get; set; }

    public string CodigoVoucher { get; set; } = null!;

    public DateTime FechaPago { get; set; }

    public int IdTipoPago { get; set; }

    public int IdExpediente { get; set; }

    public bool Activo { get; set; }

    public virtual Expediente IdExpedienteNavigation { get; set; } = null!;

    public virtual TiposPago IdTipoPagoNavigation { get; set; } = null!;
}
