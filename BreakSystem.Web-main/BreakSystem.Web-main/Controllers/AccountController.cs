using System.Data.Common;
using System.Security.Claims;
using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace BreakSystem.Web.Controllers;

public class AccountController : Controller
{
    private const string CaptchaSessionKey = "LoginCaptchaExpected";
    private const string ForgotCaptchaSessionKey = "ForgotCaptchaExpected";

    // Estado intermedio del login en dos pasos (servidor, vía sesión).
    private const string TwoFactorUserSessionKey = "2fa.pending.userId";
    private const string TwoFactorRememberSessionKey = "2fa.pending.remember";
    private const string TwoFactorStartedSessionKey = "2fa.pending.startedUnix";
    private const string TwoFactorSetupSecretSessionKey = "2fa.setup.secret";
    private static readonly TimeSpan TwoFactorWindow = TimeSpan.FromMinutes(5);

    private readonly ApplicationDbContext _context;
    private readonly ILogger<AccountController> _logger;
    private readonly UserPresenceService _userPresenceService;
    private readonly LoginAttemptTracker _loginAttempts;
    private readonly CaptchaService _captchaService;
    private readonly IPasswordResetService _passwordReset;
    private readonly IEmailSender _emailSender;
    private readonly IAccountLockoutService _lockout;
    private readonly TotpService _totp;
    private readonly ISessionService _sessions;
    private readonly PasswordHasher<Usuario> _passwordHasher = new();

    public AccountController(
        ApplicationDbContext context,
        ILogger<AccountController> logger,
        UserPresenceService userPresenceService,
        LoginAttemptTracker loginAttempts,
        CaptchaService captchaService,
        IPasswordResetService passwordReset,
        IEmailSender emailSender,
        IAccountLockoutService lockout,
        TotpService totp,
        ISessionService sessions)
    {
        _context = context;
        _logger = logger;
        _userPresenceService = userPresenceService;
        _loginAttempts = loginAttempts;
        _captchaService = captchaService;
        _passwordReset = passwordReset;
        _emailSender = emailSender;
        _lockout = lockout;
        _totp = totp;
        _sessions = sessions;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null, CancellationToken ct = default)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var correoNormalizado = (model.Correo ?? string.Empty).Trim().ToLowerInvariant();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var attemptKey = LoginAttemptTracker.BuildKey(correoNormalizado, ip);

        if (_loginAttempts.IsLockedOut(attemptKey, out var remaining))
        {
            ModelState.AddModelError(string.Empty,
                $"Demasiados intentos fallidos. Intente nuevamente en {Math.Ceiling(remaining.TotalMinutes)} minutos.");
            return View(model);
        }

        if (!ValidateImageCaptcha(CaptchaSessionKey, model.CaptchaRespuesta))
        {
            _loginAttempts.RegisterFailure(attemptKey);
            ModelState.AddModelError(nameof(LoginViewModel.CaptchaRespuesta), "El código de verificación es incorrecto. Inténtelo de nuevo.");
            return View(model);
        }

        HttpContext.Session.Remove(CaptchaSessionKey);

        try
        {
            var usuario = await _context.Usuarios
                .Include(u => u.IdRolNavigation)
                .FirstOrDefaultAsync(u => u.Correo == correoNormalizado, ct);

            if (usuario == null || !usuario.Activo)
            {
                _loginAttempts.RegisterFailure(attemptKey);
                ModelState.AddModelError(string.Empty, "Las credenciales no son válidas o la cuenta está deshabilitada.");
                return View(model);
            }

            // Bloqueo persistente por cuenta (sobrevive a reinicios / multi-instancia).
            if (_lockout.IsLockedOut(usuario, out var lockRemaining))
            {
                ModelState.AddModelError(string.Empty,
                    $"La cuenta está temporalmente bloqueada por seguridad. Intente nuevamente en {Math.Ceiling(lockRemaining.TotalMinutes)} minutos.");
                return View(model);
            }

            if (!await VerifyAndUpgradePasswordAsync(usuario, model.Password, ct))
            {
                _loginAttempts.RegisterFailure(attemptKey);
                await _lockout.RegisterFailureAsync(usuario, ct);
                ModelState.AddModelError(string.Empty, "Las credenciales no son válidas o la cuenta está deshabilitada.");
                return View(model);
            }

            _loginAttempts.Reset(attemptKey);
            await _lockout.ResetAsync(usuario, ct);

            // Si el usuario tiene 2FA activado, la contraseña no basta: se exige el código TOTP.
            if (usuario.TwoFactorEnabled && !string.IsNullOrEmpty(usuario.TwoFactorSecret))
            {
                HttpContext.Session.SetInt32(TwoFactorUserSessionKey, usuario.IdUsuario);
                HttpContext.Session.SetString(TwoFactorRememberSessionKey, model.Recordarme ? "1" : "0");
                HttpContext.Session.SetString(TwoFactorStartedSessionKey,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
                return RedirectToAction(nameof(TwoFactorLogin), new { returnUrl });
            }

            await SignInAsync(usuario, model.Recordarme);
            _userPresenceService.MarkSeen(usuario.IdUsuario);
            _logger.LogInformation("Login OK Usuario={IdUsuario} Correo={Correo} IP={Ip}",
                usuario.IdUsuario, usuario.Correo, ip);

            return RedirectToLocal(returnUrl);
        }
        catch (Exception ex) when (IsDatabaseRelated(ex))
        {
            _logger.LogError(ex, "Fallo de conexión o consulta a SQL Server durante el inicio de sesión.");
            return DatabaseLoginFailure(model);
        }
    }

    private async Task<bool> VerifyAndUpgradePasswordAsync(Usuario usuario, string password, CancellationToken ct)
    {
        var verify = PasswordVerificationResult.Failed;
        try
        {
            verify = _passwordHasher.VerifyHashedPassword(usuario, usuario.PasswordHash, password);
        }
        catch (FormatException)
        {
            // El hash almacenado no tiene el formato esperado (p.ej. contraseña en texto plano).
        }

        var ok = verify is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;

        if (!ok && usuario.PasswordHash == password)
        {
            usuario.PasswordHash = _passwordHasher.HashPassword(usuario, password);
            await _context.SaveChangesAsync(ct);
            return true;
        }

        if (verify == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash = _passwordHasher.HashPassword(usuario, password);
            await _context.SaveChangesAsync(ct);
        }

        return ok;
    }

    private async Task SignInAsync(Usuario usuario, bool recordarme = false)
    {
        var rolNombre = usuario.IdRolNavigation?.NombreRol ?? "Usuario";

        // Registra la sesión y la asocia al cookie mediante el claim «sid» (revocable).
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();
        var sessionId = await _sessions.CreateAsync(usuario.IdUsuario, ip, userAgent);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.IdUsuario.ToString()),
            new(ClaimTypes.Name, usuario.Nombre),
            new(ClaimTypes.Email, usuario.Correo),
            new(ClaimTypes.Role, rolNombre),
            new("tenant_id", usuario.IdTenant.ToString()),
            new("sid", sessionId.ToString())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        // "Recordarme" => cookie persistente (sobrevive al cierre del navegador) con caducidad explícita.
        // Sin marcarlo => cookie de sesión que expira al cerrar el navegador.
        var authProps = new AuthenticationProperties
        {
            IsPersistent = recordarme,
            AllowRefresh = true,
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = recordarme ? DateTimeOffset.UtcNow.AddDays(14) : null
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            authProps);
    }

    /// <summary>
    /// EF a veces envuelve SqlException en InvalidOperationException; recorremos la cadena interna.
    /// </summary>
    private static bool IsDatabaseRelated(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException!)
        {
            if (e is DbUpdateException or DbException) return true;
            if (string.Equals(e.GetType().Name, "SqlException", StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private IActionResult DatabaseLoginFailure(LoginViewModel model)
    {
        ModelState.AddModelError(string.Empty, "No se pudo conectar al sistema. Intente nuevamente.");
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        if (CurrentUser.TryGetId(User, out var userId))
        {
            _userPresenceService.MarkOffline(userId);

            if (CurrentSessionId() is Guid sid)
            {
                await _sessions.RevokeAsync(sid, userId);
            }
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // ─── Verificación en dos pasos: segundo paso del login ──────────────────
    [HttpGet]
    [AllowAnonymous]
    public IActionResult TwoFactorLogin(string? returnUrl = null)
    {
        if (GetPendingTwoFactorUserId() is null)
        {
            return RedirectToAction(nameof(Login));
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new TwoFactorLoginViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> TwoFactorLogin(TwoFactorLoginViewModel model, string? returnUrl = null, CancellationToken ct = default)
    {
        ViewData["ReturnUrl"] = returnUrl;

        var pending = GetPendingTwoFactorUserId();
        if (pending is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var usuario = await _context.Usuarios
            .Include(u => u.IdRolNavigation)
            .FirstOrDefaultAsync(u => u.IdUsuario == pending.Value, ct);

        if (usuario is null || !usuario.Activo || !usuario.TwoFactorEnabled || string.IsNullOrEmpty(usuario.TwoFactorSecret))
        {
            ClearPendingTwoFactor();
            return RedirectToAction(nameof(Login));
        }

        if (!_totp.Verify(usuario.TwoFactorSecret, model.Code))
        {
            ModelState.AddModelError(nameof(TwoFactorLoginViewModel.Code), "El código es incorrecto o ya caducó. Intente con el código actual de su app.");
            return View(model);
        }

        var remember = HttpContext.Session.GetString(TwoFactorRememberSessionKey) == "1";
        ClearPendingTwoFactor();

        await SignInAsync(usuario, remember);
        _userPresenceService.MarkSeen(usuario.IdUsuario);
        _logger.LogInformation("Login 2FA OK Usuario={IdUsuario} Correo={Correo}", usuario.IdUsuario, usuario.Correo);

        return RedirectToLocal(returnUrl);
    }

    // ─── Verificación en dos pasos: gestión por el propio usuario ───────────
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> TwoFactor(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);
        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        ViewBag.Enabled = usuario.TwoFactorEnabled;
        return View();
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> TwoFactorSetup(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);
        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var secret = _totp.GenerateSecret();
        HttpContext.Session.SetString(TwoFactorSetupSecretSessionKey, secret);

        PopulateSetupView(secret, usuario.Correo);
        return View(new TwoFactorSetupViewModel());
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TwoFactorSetup(TwoFactorSetupViewModel model, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);
        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var secret = HttpContext.Session.GetString(TwoFactorSetupSecretSessionKey);
        if (string.IsNullOrEmpty(secret))
        {
            return RedirectToAction(nameof(TwoFactorSetup));
        }

        if (!ModelState.IsValid)
        {
            PopulateSetupView(secret, usuario.Correo);
            return View(model);
        }

        if (!_totp.Verify(secret, model.Code))
        {
            ModelState.AddModelError(nameof(TwoFactorSetupViewModel.Code), "El código no coincide. Asegúrese de escanear el QR y usar el código actual.");
            PopulateSetupView(secret, usuario.Correo);
            return View(model);
        }

        usuario.TwoFactorSecret = secret;
        usuario.TwoFactorEnabled = true;
        await _context.SaveChangesAsync(ct);
        HttpContext.Session.Remove(TwoFactorSetupSecretSessionKey);

        _logger.LogInformation("2FA activado para Usuario={IdUsuario}", usuario.IdUsuario);
        TempData["TwoFactorMsg"] = "Verificación en dos pasos activada correctamente.";
        return RedirectToAction(nameof(TwoFactor));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DisableTwoFactor(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);
        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        usuario.TwoFactorEnabled = false;
        usuario.TwoFactorSecret = null;
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("2FA desactivado para Usuario={IdUsuario}", usuario.IdUsuario);
        TempData["TwoFactorMsg"] = "Verificación en dos pasos desactivada.";
        return RedirectToAction(nameof(TwoFactor));
    }

    // ─── Mi perfil ──────────────────────────────────────────────────────────
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Perfil(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios
            .Include(u => u.IdRolNavigation)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);

        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        return View(new MiPerfilViewModel
        {
            Nombre = usuario.Nombre,
            Correo = usuario.Correo,
            Rol = usuario.IdRolNavigation?.NombreRol ?? "—",
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Perfil(MiPerfilViewModel model, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios
            .Include(u => u.IdRolNavigation)
            .FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);

        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid)
        {
            model.Correo = usuario.Correo;
            model.Rol = usuario.IdRolNavigation?.NombreRol ?? "—";
            return View(model);
        }

        usuario.Nombre = model.Nombre.Trim();
        await _context.SaveChangesAsync(ct);
        await RefreshSignInAsync(usuario, ct);

        TempData["PerfilMsg"] = "Perfil actualizado correctamente.";
        return RedirectToAction(nameof(Perfil));
    }

    [HttpGet]
    [Authorize]
    public IActionResult CambiarMiPassword()
    {
        return View(new CambiarMiPasswordViewModel());
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarMiPassword(CambiarMiPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userId = CurrentUser.GetIdOrZero(User);
        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == userId, ct);
        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (!await VerifyAndUpgradePasswordAsync(usuario, model.PasswordActual, ct))
        {
            ModelState.AddModelError(nameof(CambiarMiPasswordViewModel.PasswordActual), "La contraseña actual no es correcta.");
            return View(model);
        }

        var policyErrors = PasswordPolicy.Validate(model.NuevaPassword);
        foreach (var error in policyErrors)
        {
            ModelState.AddModelError(nameof(CambiarMiPasswordViewModel.NuevaPassword), error);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        usuario.PasswordHash = _passwordHasher.HashPassword(usuario, model.NuevaPassword);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Contraseña cambiada por el propio usuario Id={IdUsuario}", userId);
        TempData["PerfilMsg"] = "Contraseña actualizada correctamente.";
        return RedirectToAction(nameof(Perfil));
    }

    private async Task RefreshSignInAsync(Usuario usuario, CancellationToken ct)
    {
        await _context.Entry(usuario).Reference(u => u.IdRolNavigation).LoadAsync(ct);

        var auth = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (auth?.Principal is null)
        {
            return;
        }

        var sid = auth.Principal.FindFirst("sid")?.Value;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.IdUsuario.ToString()),
            new(ClaimTypes.Name, usuario.Nombre),
            new(ClaimTypes.Email, usuario.Correo),
            new(ClaimTypes.Role, usuario.IdRolNavigation?.NombreRol ?? "Usuario"),
            new("tenant_id", usuario.IdTenant.ToString()),
        };
        if (!string.IsNullOrEmpty(sid))
        {
            claims.Add(new Claim("sid", sid));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            auth.Properties ?? new AuthenticationProperties());
    }

    // ─── Sesiones activas (dispositivos) ────────────────────────────────────
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Sessions(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        var sessions = await _sessions.GetActiveAsync(userId, ct);
        ViewBag.CurrentSessionId = CurrentSessionId();
        return View(sessions);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeSession(Guid sessionId, CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        await _sessions.RevokeAsync(sessionId, userId, ct);

        // Si el usuario revoca su propia sesión actual, se cierra sesión.
        if (CurrentSessionId() is Guid current && current == sessionId)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        TempData["TwoFactorMsg"] = "Sesión revocada correctamente.";
        return RedirectToAction(nameof(Sessions));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeOtherSessions(CancellationToken ct)
    {
        var userId = CurrentUser.GetIdOrZero(User);
        await _sessions.RevokeAllExceptAsync(userId, CurrentSessionId(), ct);
        TempData["TwoFactorMsg"] = "Se cerraron las demás sesiones.";
        return RedirectToAction(nameof(Sessions));
    }

    private Guid? CurrentSessionId()
    {
        var sid = User.FindFirst("sid")?.Value;
        return Guid.TryParse(sid, out var id) ? id : null;
    }

    private void PopulateSetupView(string secret, string correo)
    {
        ViewBag.Secret = secret;
        ViewBag.OtpAuthUri = _totp.BuildOtpAuthUri(secret, correo);
        ViewBag.QrSvg = BuildQrSvg((string)ViewBag.OtpAuthUri);
    }

    private static string BuildQrSvg(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(data);
        return svg.GetGraphic(4);
    }

    private int? GetPendingTwoFactorUserId()
    {
        var id = HttpContext.Session.GetInt32(TwoFactorUserSessionKey);
        if (id is null)
        {
            return null;
        }

        var startedStr = HttpContext.Session.GetString(TwoFactorStartedSessionKey);
        if (long.TryParse(startedStr, out var startedUnix))
        {
            var started = DateTimeOffset.FromUnixTimeSeconds(startedUnix);
            if (DateTimeOffset.UtcNow - started > TwoFactorWindow)
            {
                ClearPendingTwoFactor();
                return null;
            }
        }

        return id;
    }

    private void ClearPendingTwoFactor()
    {
        HttpContext.Session.Remove(TwoFactorUserSessionKey);
        HttpContext.Session.Remove(TwoFactorRememberSessionKey);
        HttpContext.Session.Remove(TwoFactorStartedSessionKey);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!ValidateImageCaptcha(ForgotCaptchaSessionKey, model.CaptchaRespuesta))
        {
            ModelState.AddModelError(nameof(ForgotPasswordViewModel.CaptchaRespuesta), "El código de verificación es incorrecto. Inténtelo de nuevo.");
            return View(model);
        }

        HttpContext.Session.Remove(ForgotCaptchaSessionKey);

        var correo = (model.Correo ?? string.Empty).Trim().ToLowerInvariant();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        try
        {
            var token = await _passwordReset.CreateTokenAsync(correo, ip, ct);

            // Solo se envía correo si la cuenta existe y está activa, pero la respuesta al
            // usuario es SIEMPRE la misma para no revelar qué correos están registrados.
            if (token is not null)
            {
                var resetUrl = Url.Action(
                    nameof(ResetPassword), "Account",
                    new { email = correo, token },
                    protocol: Request.Scheme,
                    host: Request.Host.Value);

                var html =
                    $"<p>Recibimos una solicitud para restablecer tu contraseña en BreakSystem.</p>" +
                    $"<p><a href=\"{resetUrl}\">Restablecer mi contraseña</a></p>" +
                    $"<p>Este enlace caduca en una hora y solo puede usarse una vez. " +
                    $"Si no solicitaste el cambio, ignora este mensaje.</p>";

                await _emailSender.SendAsync(correo, "Restablecer tu contraseña · BreakSystem", html, ct);
            }
        }
        catch (Exception ex)
        {
            // No exponemos fallos al usuario; registramos para diagnóstico.
            _logger.LogError(ex, "Error generando/enviando el enlace de restablecimiento.");
        }

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation() => View();

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(string? email, string? token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            return RedirectToAction(nameof(InvalidResetLink));
        }

        if (!await _passwordReset.IsTokenValidAsync(email, token, ct))
        {
            return RedirectToAction(nameof(InvalidResetLink));
        }

        return View(new ResetPasswordViewModel { Email = email, Token = token });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _passwordReset.ResetAsync(model.Email, model.Token, model.NuevaPassword, ct);

        if (result.Outcome == PasswordResetOutcome.InvalidToken)
        {
            return RedirectToAction(nameof(InvalidResetLink));
        }

        if (result.Outcome == PasswordResetOutcome.WeakPassword)
        {
            foreach (var error in result.Errors ?? Array.Empty<string>())
            {
                ModelState.AddModelError(nameof(ResetPasswordViewModel.NuevaPassword), error);
            }
            return View(model);
        }

        return RedirectToAction(nameof(ResetPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPasswordConfirmation() => View();

    [HttpGet]
    [AllowAnonymous]
    public IActionResult InvalidResetLink() => View();

    /// <summary>Imagen del CAPTCHA del formulario de inicio de sesión.</summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult LoginCaptcha() => RenderCaptcha(CaptchaSessionKey);

    /// <summary>Imagen del CAPTCHA del formulario de recuperación de contraseña.</summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotCaptcha() => RenderCaptcha(ForgotCaptchaSessionKey);

    private IActionResult RenderCaptcha(string sessionKey)
    {
        var captcha = _captchaService.Generate();
        HttpContext.Session.SetString(sessionKey, captcha.Code);

        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";

        return Content(captcha.Svg, "image/svg+xml");
    }

    private bool ValidateImageCaptcha(string sessionKey, string? answer)
    {
        var expected = HttpContext.Session.GetString(sessionKey);
        if (string.IsNullOrEmpty(expected)) return false;

        return string.Equals(expected, answer?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}
