using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class TwoFactorLoginViewModel
{
    [Required(ErrorMessage = "Ingrese el código de su aplicación de autenticación.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "El código debe tener 6 dígitos.")]
    [Display(Name = "Código de verificación")]
    public string Code { get; set; } = string.Empty;
}

public class TwoFactorSetupViewModel
{
    [Required(ErrorMessage = "Ingrese el código que muestra su aplicación.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "El código debe tener 6 dígitos.")]
    [Display(Name = "Código de verificación")]
    public string Code { get; set; } = string.Empty;
}
