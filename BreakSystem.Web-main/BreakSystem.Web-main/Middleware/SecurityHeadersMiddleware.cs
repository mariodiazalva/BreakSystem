namespace BreakSystem.Web.Middleware;

/// <summary>
/// Cabeceras de seguridad HTTP (CSP con nonce, X-Frame-Options, etc.).
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _environment;

    public SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
    {
        _next = next;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context, Services.Security.ICspNonceService nonce)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "SAMEORIGIN";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["X-Permitted-Cross-Domain-Policies"] = "none";

        if (!headers.ContainsKey("Content-Security-Policy"))
        {
            var cspDirectives = new List<string>
            {
                "default-src 'self'",
                "base-uri 'self'",
                "object-src 'none'",
                "frame-ancestors 'self'",
                "form-action 'self'",
                "img-src 'self' data:",
                "font-src 'self' https://fonts.gstatic.com",
                "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
                $"script-src 'self' 'unsafe-inline' 'nonce-{nonce.Nonce}'",
                "connect-src 'self'",
            };

            // En red local (HTTP) upgrade-insecure-requests bloquea CSS/JS al forzar HTTPS sin certificado.
            if (!_environment.IsDevelopment())
            {
                cspDirectives.Add("upgrade-insecure-requests");
            }

            headers["Content-Security-Policy"] = string.Join("; ", cspDirectives);
        }

        await _next(context);
    }
}

public static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();
}
