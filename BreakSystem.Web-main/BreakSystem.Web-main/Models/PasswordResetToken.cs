using System;

namespace BreakSystem.Web.Models;

/// <summary>
/// Token de restablecimiento de contraseña de un solo uso y con caducidad.
/// Por seguridad se persiste únicamente el HASH del token (SHA-256), nunca el valor en claro:
/// aunque un atacante leyera la tabla, no podría reconstruir el enlace de reseteo.
/// </summary>
public class PasswordResetToken
{
    public int IdPasswordResetToken { get; set; }

    public int IdUsuario { get; set; }

    /// <summary>Hash hexadecimal SHA-256 del token entregado al usuario.</summary>
    public string TokenHash { get; set; } = null!;

    public DateTime CreadoUtc { get; set; }

    public DateTime ExpiraUtc { get; set; }

    /// <summary>Marca de uso: una vez canjeado, el token no se vuelve a aceptar.</summary>
    public DateTime? UsadoUtc { get; set; }

    public string? IpSolicitud { get; set; }

    public virtual Usuario? Usuario { get; set; }
}
