using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Controllers.Api;

[ApiController]
[Route("api/auth")]
[IgnoreAntiforgeryToken]
[Produces("application/json")]
public class AuthApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IJwtTokenService _jwt;
    private readonly LoginAttemptTracker _loginAttempts;
    private readonly IAccountLockoutService _lockout;
    private readonly PasswordHasher<Usuario> _passwordHasher = new();

    public AuthApiController(
        ApplicationDbContext db,
        IJwtTokenService jwt,
        LoginAttemptTracker loginAttempts,
        IAccountLockoutService lockout)
    {
        _db = db;
        _jwt = jwt;
        _loginAttempts = loginAttempts;
        _lockout = lockout;
    }

    /// <summary>Emite un token JWT Bearer (requiere Jwt:Enabled y clave configurada).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login([FromBody] ApiLoginRequest request, CancellationToken ct)
    {
        if (!_jwt.IsEnabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "jwt_disabled",
                message = "La autenticación JWT no está habilitada. Configure Jwt:Enabled y Jwt:SigningKey.",
            });
        }

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { error = "invalid_request", message = "Correo y contraseña son obligatorios." });
        }

        var correo = request.Email.Trim().ToLowerInvariant();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var attemptKey = LoginAttemptTracker.BuildKey(correo, ip);

        if (_loginAttempts.IsLockedOut(attemptKey, out var remaining))
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new
            {
                error = "rate_limited",
                message = $"Demasiados intentos. Espere {Math.Ceiling(remaining.TotalMinutes)} minutos.",
            });
        }

        var usuario = await _db.Usuarios
            .Include(u => u.IdRolNavigation)
            .FirstOrDefaultAsync(u => u.Correo == correo, ct);

        if (usuario is null || !usuario.Activo)
        {
            _loginAttempts.RegisterFailure(attemptKey);
            return Unauthorized(new { error = "invalid_credentials", message = "Credenciales inválidas." });
        }

        if (_lockout.IsLockedOut(usuario, out var lockRemaining))
        {
            return StatusCode(StatusCodes.Status423Locked, new
            {
                error = "account_locked",
                message = $"Cuenta bloqueada. Intente en {Math.Ceiling(lockRemaining.TotalMinutes)} minutos.",
            });
        }

        if (!VerifyPassword(usuario, request.Password))
        {
            _loginAttempts.RegisterFailure(attemptKey);
            await _lockout.RegisterFailureAsync(usuario, ct);
            return Unauthorized(new { error = "invalid_credentials", message = "Credenciales inválidas." });
        }

        if (usuario.TwoFactorEnabled && !string.IsNullOrEmpty(usuario.TwoFactorSecret))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "two_factor_required",
                message = "Esta cuenta tiene 2FA. Use el portal web para iniciar sesión.",
            });
        }

        _loginAttempts.Reset(attemptKey);
        await _lockout.ResetAsync(usuario, ct);

        var role = usuario.IdRolNavigation?.NombreRol ?? "Usuario";
        var token = _jwt.CreateToken(usuario, role);

        return Ok(new ApiLoginResponse
        {
            AccessToken = token,
            TokenType = "Bearer",
            ExpiresInMinutes = HttpContext.RequestServices
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<JwtOptions>>().Value.ExpiryMinutes,
            User = new ApiUserInfo
            {
                Id = usuario.IdUsuario,
                Nombre = usuario.Nombre,
                Email = usuario.Correo,
                Rol = role,
                TenantId = usuario.IdTenant,
            },
        });
    }

    [HttpGet("me")]
    [Authorize(AuthenticationSchemes = AuthSchemes.Smart)]
    public IActionResult Me()
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var tenantClaim = User.FindFirst("tenant_id")?.Value;
        int? tenantId = int.TryParse(tenantClaim, out var tid) ? tid : null;

        return Ok(new ApiUserInfo
        {
            Id = userId,
            Nombre = User.Identity?.Name ?? "",
            Email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "",
            Rol = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "",
            TenantId = tenantId ?? 1,
        });
    }

    private bool VerifyPassword(Usuario usuario, string password)
    {
        var verify = PasswordVerificationResult.Failed;
        try
        {
            verify = _passwordHasher.VerifyHashedPassword(usuario, usuario.PasswordHash, password);
        }
        catch (FormatException)
        {
            // hash legacy
        }

        if (verify is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded)
        {
            return true;
        }

        return usuario.PasswordHash == password;
    }
}

public sealed class ApiLoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class ApiLoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public int ExpiresInMinutes { get; set; }
    public ApiUserInfo User { get; set; } = new();
}

public sealed class ApiUserInfo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public int TenantId { get; set; }
}
