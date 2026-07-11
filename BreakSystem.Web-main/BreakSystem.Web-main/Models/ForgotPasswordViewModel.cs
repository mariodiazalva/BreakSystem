using System.ComponentModel.DataAnnotations;

namespace BreakSystem.Web.Models;

public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Ingrese un correo electrónico válido.")]
    [Display(Name = "Correo electrónico")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escriba el código de verificación.")]
    [Display(Name = "Código de verificación")]
    public string CaptchaRespuesta { get; set; } = string.Empty;
}
