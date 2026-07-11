using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class TenantsIndexViewModel
{
    public List<TenantListItemViewModel> Items { get; set; } = [];
}

public class TenantListItemViewModel
{
    public int IdTenant { get; set; }

    public string Codigo { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public bool Activo { get; set; }

    public int UsuariosCount { get; set; }

    public int ExpedientesCount { get; set; }
}

public class TenantFormViewModel
{
    public int IdTenant { get; set; }

    [Required, StringLength(30)]
    [RegularExpression(@"^[a-z0-9\-]+$", ErrorMessage = "Use solo minúsculas, números y guiones.")]
    [Display(Name = "Código")]
    public string Codigo { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "Nombre del despacho")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Activo")]
    public bool Activo { get; set; } = true;
}
