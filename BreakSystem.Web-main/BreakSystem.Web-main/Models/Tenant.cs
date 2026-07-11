namespace BreakSystem.Web.Models;

public partial class Tenant
{
    public int IdTenant { get; set; }

    public string Codigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public bool Activo { get; set; }

    public virtual ICollection<Usuario> Usuarios { get; set; } = new List<Usuario>();

    public virtual ICollection<Expediente> Expedientes { get; set; } = new List<Expediente>();
}
