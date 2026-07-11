namespace BreakSystem.Web.Services.Reportes;

/// <summary>
/// Genera exportaciones del panel administrativo (Fase 7).
/// </summary>
public interface IAdminDashboardReportService
{
    Task<byte[]> BuildDashboardCsvAsync(CancellationToken ct = default);

    Task<byte[]> BuildDashboardPdfAsync(CancellationToken ct = default);
}
