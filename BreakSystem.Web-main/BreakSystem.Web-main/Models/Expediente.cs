using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public partial class Expediente
{
    public int IdExpediente { get; set; }

    public string CodigoExpediente { get; set; } = null!;

    public string? Descripcion { get; set; }

    public DateTime FechaRegistro { get; set; }

    public int IdEstado { get; set; }

    public int IdTipoExpediente { get; set; }

    public DateTime? FechaAudiencia { get; set; }

    public DateTime? FechaFundado { get; set; }

    public DateTime? FechaDisolucion { get; set; }

    public DateOnly? FechaMatrimonio { get; set; }

    public int IdUsuarioCreador { get; set; }

    /// <summary>Usuario con rol Cliente vinculado al expediente (portal de consulta).</summary>
    public int? IdUsuarioCliente { get; set; }

    /// <summary>Despacho / inquilino al que pertenece el expediente.</summary>
    public int IdTenant { get; set; } = 1;

    public bool Activo { get; set; }

    public virtual ICollection<Conyuge> Conyuges { get; set; } = new List<Conyuge>();

    public virtual ICollection<Documento> Documentos { get; set; } = new List<Documento>();

    public virtual ICollection<Historiale> Historiales { get; set; } = new List<Historiale>();

    public virtual EstadosExpediente IdEstadoNavigation { get; set; } = null!;

    public virtual Usuario IdUsuarioCreadorNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioClienteNavigation { get; set; }

    public virtual Tenant IdTenantNavigation { get; set; } = null!;

    public virtual TipoExpediente? TipoExpediente { get; set; }

    public virtual ICollection<Pago> Pagos { get; set; } = new List<Pago>();
}
