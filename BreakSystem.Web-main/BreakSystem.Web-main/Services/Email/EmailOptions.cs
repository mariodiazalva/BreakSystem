namespace BreakSystem.Web.Services.Email;

/// <summary>Configuración de correo (<c>Email</c> en appsettings).</summary>
public sealed class EmailOptions
{
    /// <summary><c>Log</c> (solo registra) o <c>Smtp</c> (envío real).</summary>
    public string Mode { get; set; } = "Log";

    public string FromAddress { get; set; } = "noreply@breaksystem.local";

    public string FromName { get; set; } = "BreakSystem";

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 587;

    public bool UseSsl { get; set; } = true;

    public string? Username { get; set; }

    public string? Password { get; set; }
}
