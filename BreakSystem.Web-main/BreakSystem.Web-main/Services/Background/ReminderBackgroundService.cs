using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Background;

/// <summary>
/// Revisa audiencias y eventos del calendario próximos y envía recordatorios por correo
/// (una vez por clave única).
/// </summary>
public sealed class ReminderBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReminderBackgroundService> _logger;
    private readonly NotificationEmailOptions _emailOptions;

    public ReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReminderBackgroundService> logger,
        IOptions<NotificationEmailOptions> emailOptions)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _emailOptions = emailOptions.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Pequeña espera al arranque para no competir con migraciones.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessRemindersAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando recordatorios automáticos.");
            }

            await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
        }
    }

    private async Task ProcessRemindersAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var email = scope.ServiceProvider.GetRequiredService<IUserEmailNotificationService>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var manana = DateTime.Today.AddDays(1);

        // Audiencias de expedientes mañana.
        var audiencias = await db.Expedientes
            .AsNoTracking()
            .Where(e => e.Activo && e.FechaAudiencia.HasValue && e.FechaAudiencia.Value.Date == manana)
            .Select(e => new
            {
                e.IdExpediente,
                e.CodigoExpediente,
                e.IdUsuarioCreador,
                e.IdUsuarioCliente,
                Fecha = e.FechaAudiencia!.Value,
            })
            .ToListAsync(ct);

        foreach (var a in audiencias)
        {
            var clave = $"audiencia:{a.IdExpediente}:{manana:yyyyMMdd}";
            if (!await TryMarkSentAsync(db, clave, ct))
            {
                continue;
            }

            var subject = $"Recordatorio: audiencia mañana · {a.CodigoExpediente}";
            var html = $"<p>El expediente <strong>{a.CodigoExpediente}</strong> tiene audiencia el <strong>{a.Fecha:dd/MM/yyyy}</strong>.</p>";

            await email.TryNotifyAsync(a.IdUsuarioCreador, subject, html, ct);
            if (a.IdUsuarioCliente is > 0)
            {
                await email.TryNotifyAsync(a.IdUsuarioCliente.Value, subject, html, ct);
            }

            if (a.IdUsuarioCliente is > 0)
            {
                await notifications.SincronizarAlertasAsync(a.IdUsuarioCliente.Value, esAdmin: false, ct);
            }

            await notifications.SincronizarAlertasAsync(a.IdUsuarioCreador, esAdmin: false, ct);
        }

        // Eventos personales de calendario mañana.
        var eventos = await db.EventosCalendario
            .AsNoTracking()
            .Where(e => e.Activo && e.FechaInicio.Date == manana)
            .Select(e => new { e.IdEvento, e.IdUsuario, e.Titulo, e.FechaInicio })
            .ToListAsync(ct);

        foreach (var ev in eventos)
        {
            var clave = $"evento:{ev.IdEvento}:{manana:yyyyMMdd}";
            if (!await TryMarkSentAsync(db, clave, ct))
            {
                continue;
            }

            var subject = $"Recordatorio: {ev.Titulo} mañana";
            var html = $"<p>Tiene programado «<strong>{System.Net.WebUtility.HtmlEncode(ev.Titulo)}</strong>» el {ev.FechaInicio:dd/MM/yyyy HH:mm}.</p>";
            await email.TryNotifyAsync(ev.IdUsuario, subject, html, ct);
            await notifications.SincronizarAlertasAsync(ev.IdUsuario, esAdmin: false, ct);
        }

        if (audiencias.Count > 0 || eventos.Count > 0)
        {
            _logger.LogInformation(
                "Recordatorios enviados: {Audiencias} audiencia(s), {Eventos} evento(s).",
                audiencias.Count, eventos.Count);
        }
    }

    private static async Task<bool> TryMarkSentAsync(ApplicationDbContext db, string clave, CancellationToken ct)
    {
        if (await db.RecordatoriosEmail.AnyAsync(r => r.Clave == clave, ct))
        {
            return false;
        }

        db.RecordatoriosEmail.Add(new RecordatorioEmail
        {
            Clave = clave,
            EnviadoUtc = DateTime.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }
}
