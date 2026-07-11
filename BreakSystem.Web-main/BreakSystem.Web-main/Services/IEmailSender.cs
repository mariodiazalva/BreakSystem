namespace BreakSystem.Web.Services;

/// <summary>
/// Abstracción de envío de correo. Permite sustituir el transporte (SMTP, SendGrid, Azure
/// Communication Services) sin tocar la lógica de negocio. La implementación por defecto
/// (<see cref="LoggingEmailSender"/>) registra el contenido en el log para entornos sin SMTP.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>
/// Implementación de desarrollo: no envía correo real, escribe el asunto y el cuerpo en el log
/// (Serilog). Útil para QA/demo y para no filtrar enlaces de reseteo a un SMTP no controlado.
/// Reemplazar por una implementación SMTP/proveedor en producción.
/// </summary>
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[EMAIL SIMULADO] Para={To} Asunto={Subject}\n{Body}",
            to, subject, htmlBody);
        return Task.CompletedTask;
    }
}
