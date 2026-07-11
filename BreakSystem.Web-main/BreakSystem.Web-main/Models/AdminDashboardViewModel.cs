namespace BreakSystem.Web.Models;

public class AdminDashboardViewModel
{
    public int Pendientes { get; set; }
    public int AprobadosHoy { get; set; }
    public int RechazadosHoy { get; set; }

    // Indicadores adicionales: contexto de la semana actual.
    public int AprobadosSemana { get; set; }
    public int RechazadosSemana { get; set; }

    public int TotalDocumentos { get; set; }

    // Solo se completan cuando el usuario es Administrador.
    public int? TotalUsuariosActivos { get; set; }
    public int? TotalExpedientesActivos { get; set; }

    // Analítica (solo Administrador): distribución por estado y altas por mes.
    public List<string> EstadosLabels { get; set; } = new();
    public List<int> EstadosData { get; set; } = new();
    public List<string> MesesLabels { get; set; } = new();
    public List<int> MesesData { get; set; } = new();

    public bool TieneAnalitica => MesesLabels.Count > 0 || EstadosLabels.Count > 0;
}
