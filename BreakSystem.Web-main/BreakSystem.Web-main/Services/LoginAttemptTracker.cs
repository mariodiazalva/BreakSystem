using System.Collections.Concurrent;

namespace BreakSystem.Web.Services;

/// <summary>
/// Rastrea intentos fallidos de login en memoria y aplica un bloqueo temporal por
/// combinación correo+IP. Útil contra ataques de fuerza bruta sin necesidad de
/// agregar columnas/timestamp a la tabla Usuarios.
/// </summary>
public class LoginAttemptTracker
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan AttemptWindow = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, AttemptState> _state = new(StringComparer.OrdinalIgnoreCase);

    public bool IsLockedOut(string key, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!_state.TryGetValue(key, out var s)) return false;

        if (s.LockedUntilUtc is DateTime until && until > DateTime.UtcNow)
        {
            remaining = until - DateTime.UtcNow;
            return true;
        }

        return false;
    }

    public void RegisterFailure(string key)
    {
        _state.AddOrUpdate(key,
            _ => new AttemptState
            {
                FailCount = 1,
                FirstFailUtc = DateTime.UtcNow
            },
            (_, prev) =>
            {
                // Reinicia la ventana si ya pasó el periodo de evaluación.
                if (DateTime.UtcNow - prev.FirstFailUtc > AttemptWindow)
                {
                    return new AttemptState
                    {
                        FailCount = 1,
                        FirstFailUtc = DateTime.UtcNow
                    };
                }

                prev.FailCount++;
                if (prev.FailCount >= MaxFailedAttempts)
                {
                    prev.LockedUntilUtc = DateTime.UtcNow.Add(LockoutDuration);
                }
                return prev;
            });
    }

    public void Reset(string key)
    {
        _state.TryRemove(key, out _);
    }

    public static string BuildKey(string? email, string? ip)
    {
        return $"{email?.Trim().ToLowerInvariant()}|{ip ?? "?"}";
    }

    private class AttemptState
    {
        public int FailCount { get; set; }
        public DateTime FirstFailUtc { get; set; }
        public DateTime? LockedUntilUtc { get; set; }
    }
}
