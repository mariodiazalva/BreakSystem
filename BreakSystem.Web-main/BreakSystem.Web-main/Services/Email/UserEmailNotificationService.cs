using BreakSystem.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Email;

public interface IUserEmailNotificationService
{
    Task TryNotifyAsync(int userId, string subject, string htmlBody, CancellationToken ct = default);

    Task TryNotifyAsync(string email, string subject, string htmlBody, CancellationToken ct = default);
}

public sealed class UserEmailNotificationService : IUserEmailNotificationService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailSender _emailSender;
    private readonly NotificationEmailOptions _options;
    private readonly ILogger<UserEmailNotificationService> _logger;

    public UserEmailNotificationService(
        ApplicationDbContext db,
        IEmailSender emailSender,
        IOptions<NotificationEmailOptions> options,
        ILogger<UserEmailNotificationService> logger)
    {
        _db = db;
        _emailSender = emailSender;
        _options = options.Value;
        _logger = logger;
    }

    public async Task TryNotifyAsync(int userId, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            return;
        }

        var correo = await _db.Usuarios
            .AsNoTracking()
            .Where(u => u.IdUsuario == userId && u.Activo)
            .Select(u => u.Correo)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(correo))
        {
            return;
        }

        await TryNotifyAsync(correo, subject, htmlBody, ct);
    }

    public async Task TryNotifyAsync(string email, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        try
        {
            var body = htmlBody.Contains("<p>", StringComparison.OrdinalIgnoreCase)
                ? htmlBody
                : $"<p>{System.Net.WebUtility.HtmlEncode(htmlBody)}</p>";

            if (!body.Contains(_options.BaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                body += $"<p class=\"small\">Acceda a <a href=\"{_options.BaseUrl}\">BreakSystem</a> para más detalle.</p>";
            }

            await _emailSender.SendAsync(email.Trim(), subject, body, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo enviar notificación por correo a {Email}", email);
        }
    }
}
