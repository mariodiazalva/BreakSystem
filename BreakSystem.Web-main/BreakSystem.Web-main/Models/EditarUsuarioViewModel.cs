using System;
using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class EditarUsuarioViewModel
{
    public int IdUsuario { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Ingrese un correo valido.")]
    [Display(Name = "Correo electronico")]
    public string Correo { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Rol")]
    public int IdRol { get; set; }

    [Display(Name = "Despacho")]
    public int IdTenant { get; set; } = 1;

    [Display(Name = "Activo")]
    public bool Activo { get; set; }

    public DateTime FechaCreacion { get; set; }
}
