using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class CambiarPasswordViewModel
{
    public int IdUsuario { get; set; }

    [Display(Name = "Usuario")]
    public string NombreUsuario { get; set; } = string.Empty;

    [Display(Name = "Correo")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [DataType(DataType.Password)]
    [MinLength(8, ErrorMessage = "Mínimo 8 caracteres.")]
    [Display(Name = "Nueva contraseña")]
    public string NuevaPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirme la contraseña.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NuevaPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    [Display(Name = "Confirmar contraseña")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}
