using BreakSystem.Web.Data;
using BreakSystem.Web.Models;

namespace BreakSystem.Web.Services;

/// <summary>
/// Bloqueo de cuenta PERSISTENTE por usuario (sobrevive a reinicios y funciona con varias
/// instancias, a diferencia de <see cref="LoginAttemptTracker"/>, que es en memoria por IP).
/// Tras <see cref="MaxFailedAttempts"/> fallos consecutivos la cuenta queda bloqueada
/// durante <see cref="LockoutDuration"/>.
/// </summary>
public interface IAccountLockoutService
{
    bool IsLockedOut(Usuario usuario, out TimeSpan remaining);
    Task RegisterFailureAsync(Usuario usuario, CancellationToken ct = default);
    Task ResetAsync(Usuario usuario, CancellationToken ct = default);
}

public class AccountLockoutService : IAccountLockoutService
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly ApplicationDbContext _db;
    private readonly ILogger<AccountLockoutService> _logger;

    public AccountLockoutService(ApplicationDbContext db, ILogger<AccountLockoutService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public bool IsLockedOut(Usuario usuario, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (usuario.LockoutEndUtc is DateTime until && until > DateTime.UtcNow)
        {
            remaining = until - DateTime.UtcNow;
            return true;
        }

        return false;
    }

    public async Task RegisterFailureAsync(Usuario usuario, CancellationToken ct = default)
    {
        // Si el bloqueo anterior ya expiró, el contador parte de cero.
        if (usuario.LockoutEndUtc is DateTime end && end <= DateTime.UtcNow)
        {
            usuario.AccessFailedCount = 0;
            usuario.LockoutEndUtc = null;
        }

        usuario.AccessFailedCount++;

        if (usuario.AccessFailedCount >= MaxFailedAttempts)
        {
            usuario.LockoutEndUtc = DateTime.UtcNow.Add(LockoutDuration);
            usuario.AccessFailedCount = 0;
            _logger.LogWarning("Cuenta bloqueada por intentos fallidos. Usuario={IdUsuario}", usuario.IdUsuario);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ResetAsync(Usuario usuario, CancellationToken ct = default)
    {
        if (usuario.AccessFailedCount == 0 && usuario.LockoutEndUtc is null)
        {
            return;
        }

        usuario.AccessFailedCount = 0;
        usuario.LockoutEndUtc = null;
        await _db.SaveChangesAsync(ct);
    }
}
