using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Tenancy;

/// <summary>
/// Resuelve el inquilino activo desde el claim <c>tenant_id</c> del usuario autenticado
/// o, en su defecto, desde la cabecera configurada (solo cuando multi-tenant está activo).
/// </summary>
public sealed class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _http;
    private readonly TenancyOptions _options;

    public HttpTenantContext(IHttpContextAccessor http, IOptions<TenancyOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public bool IsMultiTenantEnabled => _options.Enabled;

    public int? TenantId
    {
        get
        {
            if (!_options.Enabled)
            {
                return null;
            }

            var user = _http.HttpContext?.User;
            var claim = user?.FindFirst("tenant_id")?.Value;
            if (int.TryParse(claim, out var fromClaim))
            {
                return fromClaim;
            }

            var header = _http.HttpContext?.Request.Headers[_options.HeaderName].FirstOrDefault();
            if (int.TryParse(header, out var fromHeader))
            {
                return fromHeader;
            }

            return _options.DefaultTenantId;
        }
    }
}
