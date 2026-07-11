namespace BreakSystem.Web.Services.Tenancy;

/// <summary>Implementación mono-tenant: no filtra por inquilino.</summary>
public sealed class DefaultTenantContext : ITenantContext
{
    public int? TenantId => null;
    public bool IsMultiTenantEnabled => false;
}
