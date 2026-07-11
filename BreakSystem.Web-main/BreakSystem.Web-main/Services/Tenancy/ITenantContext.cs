namespace BreakSystem.Web.Services.Tenancy;

/// <summary>
/// Contexto de inquilino (Fase 10). Hoy la app es mono-tenant; esta abstracción permite
/// filtrar por oficina/empresa en el futuro sin reescribir controladores.
/// </summary>
public interface ITenantContext
{
    /// <summary>Null = tenant único / no configurado.</summary>
    int? TenantId { get; }

    bool IsMultiTenantEnabled { get; }
}
