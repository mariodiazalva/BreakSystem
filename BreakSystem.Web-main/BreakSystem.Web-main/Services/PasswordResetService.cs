using System.Security.Cryptography;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services;

public enum PasswordResetOutcome
{
    Success,
    InvalidToken,
    WeakPassword
}

public readonly record struct PasswordResetResult(PasswordResetOutcome Outcome, IReadOnlyList<string>? Errors = null)
{
    public bool Succeeded => Outcome == PasswordResetOutcome.Success;
}

/// <summary>
/// Gestiona el ciclo de vida de los tokens de restablecimiento de contraseña:
/// generación criptográfica, almacenamiento por hash, validación con caducidad y un solo uso.
/// </summary>
public interface IPasswordResetService
{
    /// <summary>
    /// Genera un token para el correo indicado. Devuelve el token EN CLARO (para el enlace) o
    /// <c>null</c> si el usuario no existe o está inactivo. Nunca revela esa diferencia al exterior.
    /// </summary>
    Task<string?> CreateTokenAsync(string email, string? ip, CancellationToken ct = default);

    Task<bool> IsTokenValidAsync(string email, string rawToken, CancellationToken ct = default);

    Task<PasswordResetResult> ResetAsync(string email, string rawToken, string newPassword, CancellationToken ct = default);
}

public class PasswordResetService : IPasswordResetService
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    private readonly ApplicationDbContext _db;
    private readonly ILogger<PasswordResetService> _logger;
    private readonly PasswordHasher<Usuario> _passwordHasher = new();

    public PasswordResetService(ApplicationDbContext db, ILogger<PasswordResetService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<string?> CreateTokenAsync(string email, string? ip, CancellationToken ct = default)
    {
        var normalized = Normalize(email);
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Correo == normalized && u.Activo, ct);
        if (usuario is null)
        {
            return null;
        }

        // Invalida tokens previos sin usar del mismo usuario (un solo enlace activo a la vez).
        var now = DateTime.UtcNow;
        var previos = await _db.PasswordResetTokens
            .Where(t => t.IdUsuario == usuario.IdUsuario && t.UsadoUtc == null)
            .ToListAsync(ct);
        foreach (var p in previos)
        {
            p.UsadoUtc = now;
        }

        var rawToken = GenerateRawToken();
        _db.PasswordResetTokens.Add(new PasswordResetToken
        {
            IdUsuario = usuario.IdUsuario,
            TokenHash = HashToken(rawToken),
            CreadoUtc = now,
            ExpiraUtc = now.Add(TokenLifetime),
            IpSolicitud = ip
        });

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Token de reseteo generado para Usuario={IdUsuario}.", usuario.IdUsuario);
        return rawToken;
    }

    public async Task<bool> IsTokenValidAsync(string email, string rawToken, CancellationToken ct = default)
    {
        var (usuario, token) = await FindUsableTokenAsync(email, rawToken, ct);
        return usuario is not null && token is not null;
    }

    public async Task<PasswordResetResult> ResetAsync(string email, string rawToken, string newPassword, CancellationToken ct = default)
    {
        var policyErrors = PasswordPolicy.Validate(newPassword);
        if (policyErrors.Count > 0)
        {
            return new PasswordResetResult(PasswordResetOutcome.WeakPassword, policyErrors);
        }

        var (usuario, token) = await FindUsableTokenAsync(email, rawToken, ct);
        if (usuario is null || token is null)
        {
            return new PasswordResetResult(PasswordResetOutcome.InvalidToken);
        }

        usuario.PasswordHash = _passwordHasher.HashPassword(usuario, newPassword);
        token.UsadoUtc = DateTime.UtcNow;

        // Invalida cualquier otro token vivo del usuario tras un reseteo exitoso.
        var otros = await _db.PasswordResetTokens
            .Where(t => t.IdUsuario == usuario.IdUsuario && t.UsadoUtc == null && t.IdPasswordResetToken != token.IdPasswordResetToken)
            .ToListAsync(ct);
        foreach (var o in otros)
        {
            o.UsadoUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Contraseña restablecida para Usuario={IdUsuario}.", usuario.IdUsuario);
        return new PasswordResetResult(PasswordResetOutcome.Success);
    }

    private async Task<(Usuario? usuario, PasswordResetToken? token)> FindUsableTokenAsync(
        string email, string rawToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return (null, null);
        }

        var normalized = Normalize(email);
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Correo == normalized && u.Activo, ct);
        if (usuario is null)
        {
            return (null, null);
        }

        var hash = HashToken(rawToken);
        var now = DateTime.UtcNow;
        var token = await _db.PasswordResetTokens.FirstOrDefaultAsync(
            t => t.IdUsuario == usuario.IdUsuario
                 && t.TokenHash == hash
                 && t.UsadoUtc == null
                 && t.ExpiraUtc > now,
            ct);

        return token is null ? (null, null) : (usuario, token);
    }

    private static string Normalize(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    private static string GenerateRawToken()
    {
        // 32 bytes de entropía → token URL-safe (base64url sin relleno).
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static string HashToken(string rawToken)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(rawToken);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash); // 64 chars
    }
}
