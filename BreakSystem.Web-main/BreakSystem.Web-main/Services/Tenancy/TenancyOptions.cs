namespace BreakSystem.Web.Services.Tenancy;

public sealed class TenancyOptions
{
    /// <summary>Si es false, todos los usuarios ven todos los expedientes (modo mono-inquilino).</summary>
    public bool Enabled { get; set; }

    public int DefaultTenantId { get; set; } = 1;

    public string HeaderName { get; set; } = "X-Tenant-Id";
}
