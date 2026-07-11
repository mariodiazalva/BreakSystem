using System;

namespace BreakSystem.Web.Models;

/// <summary>
/// Registro de una sesión iniciada por un usuario. Permite listar dispositivos/sesiones
/// activas y revocarlas individualmente o en bloque. El cookie de autenticación lleva el
/// <see cref="SessionId"/> como claim «sid»; si la sesión se revoca, el siguiente request
/// con ese cookie se invalida.
/// </summary>
public class UserSession
{
    public int IdUserSession { get; set; }

    public int IdUsuario { get; set; }

    public Guid SessionId { get; set; }

    public DateTime CreadoUtc { get; set; }

    public DateTime UltimoAccesoUtc { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    /// <summary>Null = sesión activa. Con valor = sesión revocada/cerrada.</summary>
    public DateTime? RevocadoUtc { get; set; }

    public virtual Usuario? Usuario { get; set; }
}
