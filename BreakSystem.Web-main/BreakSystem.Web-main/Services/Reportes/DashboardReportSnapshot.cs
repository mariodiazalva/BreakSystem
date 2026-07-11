namespace BreakSystem.Web.Services.Reportes;

internal sealed class DashboardReportSnapshot
{
    public int Pendientes { get; init; }
    public int AprobadosHoy { get; init; }
    public int RechazadosHoy { get; init; }
    public int AprobadosSemana { get; init; }
    public int RechazadosSemana { get; init; }
    public int TotalDocumentos { get; init; }
    public int UsuariosActivos { get; init; }
    public int ExpedientesActivos { get; init; }
    public List<(string Nombre, int Total)> PorEstado { get; init; } = new();
    public List<(string Mes, int Total)> AltasMensuales { get; init; } = new();
}
