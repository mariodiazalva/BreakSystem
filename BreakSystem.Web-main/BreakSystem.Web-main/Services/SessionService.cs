using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services;

/// <summary>
/// Registro y revocación de sesiones de usuario. Soporta listado de sesiones activas
/// (dispositivos), revocación individual y cierre del resto de sesiones.
/// </summary>
public interface ISessionService
{
    Task<Guid> CreateAsync(int idUsuario, string? ip, string? userAgent, CancellationToken ct = default);
    Task<bool> IsActiveAsync(Guid sessionId, CancellationToken ct = default);
    Task TouchAsync(Guid sessionId, string? ip, CancellationToken ct = default);
    Task RevokeAsync(Guid sessionId, int idUsuario, CancellationToken ct = default);
    Task RevokeAllExceptAsync(int idUsuario, Guid? exceptSessionId, CancellationToken ct = default);
    Task<IReadOnlyList<UserSession>> GetActiveAsync(int idUsuario, CancellationToken ct = default);
}

public class SessionService : ISessionService
{
    private readonly ApplicationDbContext _db;

    public SessionService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<Guid> CreateAsync(int idUsuario, string? ip, string? userAgent, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var session = new UserSession
        {
            IdUsuario = idUsuario,
            SessionId = Guid.NewGuid(),
            CreadoUtc = now,
            UltimoAccesoUtc = now,
            IpAddress = ip,
            UserAgent = Truncate(userAgent, 256)
        };

        _db.UserSessions.Add(session);
        await _db.SaveChangesAsync(ct);
        return session.SessionId;
    }

    public Task<bool> IsActiveAsync(Guid sessionId, CancellationToken ct = default) =>
        _db.UserSessions.AsNoTracking()
            .AnyAsync(s => s.SessionId == sessionId && s.RevocadoUtc == null, ct);

    public async Task TouchAsync(Guid sessionId, string? ip, CancellationToken ct = default)
    {
        var session = await _db.UserSessions
            .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.RevocadoUtc == null, ct);
        if (session is null)
        {
            return;
        }

        session.UltimoAccesoUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(ip))
        {
            session.IpAddress = ip;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokeAsync(Guid sessionId, int idUsuario, CancellationToken ct = default)
    {
        var session = await _db.UserSessions
            .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.IdUsuario == idUsuario && s.RevocadoUtc == null, ct);
        if (session is null)
        {
            return;
        }

        session.RevocadoUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokeAllExceptAsync(int idUsuario, Guid? exceptSessionId, CancellationToken ct = default)
    {
        var sessions = await _db.UserSessions
            .Where(s => s.IdUsuario == idUsuario && s.RevocadoUtc == null)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var s in sessions)
        {
            if (exceptSessionId.HasValue && s.SessionId == exceptSessionId.Value)
            {
                continue;
            }

            s.RevocadoUtc = now;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<UserSession>> GetActiveAsync(int idUsuario, CancellationToken ct = default)
    {
        return await _db.UserSessions.AsNoTracking()
            .Where(s => s.IdUsuario == idUsuario && s.RevocadoUtc == null)
            .OrderByDescending(s => s.UltimoAccesoUtc)
            .ToListAsync(ct);
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}
