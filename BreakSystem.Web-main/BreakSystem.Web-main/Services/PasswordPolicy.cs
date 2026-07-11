using System.Linq;

namespace BreakSystem.Web.Services;

/// <summary>
/// Reglas de robustez de contraseña centralizadas (OWASP ASVS 2.1):
/// longitud mínima y presencia de mayúscula, minúscula y dígito.
/// Reutilizable en reseteo, alta y cambio de contraseña, y en la futura migración a Identity.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static IReadOnlyList<string> Validate(string? password)
    {
        var errors = new List<string>();

        if (string.IsNullOrEmpty(password))
        {
            errors.Add("La contraseña es obligatoria.");
            return errors;
        }

        if (password.Length < MinLength)
            errors.Add($"Debe tener al menos {MinLength} caracteres.");

        if (password.Length > MaxLength)
            errors.Add($"No debe superar los {MaxLength} caracteres.");

        if (!password.Any(char.IsUpper))
            errors.Add("Debe incluir al menos una letra mayúscula.");

        if (!password.Any(char.IsLower))
            errors.Add("Debe incluir al menos una letra minúscula.");

        if (!password.Any(char.IsDigit))
            errors.Add("Debe incluir al menos un número.");

        return errors;
    }

    public static bool IsValid(string? password) => Validate(password).Count == 0;
}
