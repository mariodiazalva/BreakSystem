using BreakSystem.Web.Data;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BreakSystem.Web.Services.Reportes;

public class AdminDashboardReportService : IAdminDashboardReportService
{
    private readonly ApplicationDbContext _context;

    static AdminDashboardReportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public AdminDashboardReportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<byte[]> BuildDashboardCsvAsync(CancellationToken ct = default)
    {
        var snap = await LoadSnapshotAsync(ct);
        var rows = new List<IReadOnlyList<string?>>
        {
            new[] { "Sección", "Métrica", "Valor" },
            new[] { "KPI", "Documentos pendientes", snap.Pendientes.ToString() },
            new[] { "KPI", "Aprobados hoy", snap.AprobadosHoy.ToString() },
            new[] { "KPI", "Rechazados hoy", snap.RechazadosHoy.ToString() },
            new[] { "KPI", "Aprobados semana", snap.AprobadosSemana.ToString() },
            new[] { "KPI", "Rechazados semana", snap.RechazadosSemana.ToString() },
            new[] { "KPI", "Total documentos", snap.TotalDocumentos.ToString() },
            new[] { "KPI", "Usuarios activos", snap.UsuariosActivos.ToString() },
            new[] { "KPI", "Expedientes activos", snap.ExpedientesActivos.ToString() },
        };

        foreach (var e in snap.PorEstado)
        {
            rows.Add(new[] { "Expedientes por estado", e.Nombre, e.Total.ToString() });
        }

        foreach (var m in snap.AltasMensuales)
        {
            rows.Add(new[] { "Altas mensuales", m.Mes, m.Total.ToString() });
        }

        return CsvWriter.ToCsvBytes(rows);
    }

    public Task<byte[]> BuildDashboardPdfAsync(CancellationToken ct = default)
        => BuildDashboardPdfInternalAsync(ct);

    private async Task<byte[]> BuildDashboardPdfInternalAsync(CancellationToken ct)
    {
        var snap = await LoadSnapshotAsync(ct);
        var generado = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("BreakSystem — Informe ejecutivo").FontSize(18).SemiBold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Generado: {generado}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Item().Text("Indicadores operativos").FontSize(12).SemiBold();
                    col.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(1);
                        });

                        void Row(string label, int value)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(label);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(value.ToString());
                        }

                        Row("Documentos pendientes", snap.Pendientes);
                        Row("Aprobados hoy", snap.AprobadosHoy);
                        Row("Rechazados hoy", snap.RechazadosHoy);
                        Row("Aprobados semana", snap.AprobadosSemana);
                        Row("Rechazados semana", snap.RechazadosSemana);
                        Row("Total documentos", snap.TotalDocumentos);
                        Row("Usuarios activos", snap.UsuariosActivos);
                        Row("Expedientes activos", snap.ExpedientesActivos);
                    });

                    col.Item().PaddingTop(16).Text("Expedientes por estado").FontSize(12).SemiBold();
                    col.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(1);
                        });
                        foreach (var e in snap.PorEstado)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.Nombre);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(e.Total.ToString());
                        }
                    });

                    col.Item().PaddingTop(16).Text("Altas mensuales (6 meses)").FontSize(12).SemiBold();
                    col.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(1);
                        });
                        foreach (var m in snap.AltasMensuales)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(m.Mes);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(m.Total.ToString());
                        }
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("BreakSystem · ").FontSize(8);
                    text.Span("Documento confidencial").FontSize(8).Italic();
                });
            });
        });

        return pdf.GeneratePdf();
    }

    private async Task<DashboardReportSnapshot> LoadSnapshotAsync(CancellationToken ct)
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var inicioSemana = today.AddDays(-(int)today.DayOfWeek);

        var docs = _context.DocumentosPendientesAprobacion.AsNoTracking();
        var stats = await docs
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Pendientes = g.Count(d => d.Estado == "Pendiente"),
                AprobadosHoy = g.Count(d => d.Estado == "Aprobado" && d.FechaSubida >= today && d.FechaSubida < tomorrow),
                RechazadosHoy = g.Count(d => d.Estado == "Rechazado" && d.FechaSubida >= today && d.FechaSubida < tomorrow),
                AprobadosSemana = g.Count(d => d.Estado == "Aprobado" && d.FechaSubida >= inicioSemana),
                RechazadosSemana = g.Count(d => d.Estado == "Rechazado" && d.FechaSubida >= inicioSemana),
                Total = g.Count(),
            })
            .FirstOrDefaultAsync(ct);

        var porEstado = await _context.EstadosExpedientes
            .AsNoTracking()
            .Where(es => es.Activo)
            .OrderBy(es => es.OrdenProceso)
            .Select(es => new
            {
                es.NombreEstado,
                Total = _context.Expedientes.Count(e => e.IdEstado == es.IdEstado),
            })
            .ToListAsync(ct);

        var hoy = DateTime.Today;
        var desde = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-5);
        var altas = await _context.Expedientes
            .AsNoTracking()
            .Where(e => e.FechaRegistro >= desde)
            .GroupBy(e => new { e.FechaRegistro.Year, e.FechaRegistro.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Count() })
            .ToListAsync(ct);

        var meses = Enumerable.Range(0, 6).Select(i => desde.AddMonths(i)).ToList();
        var cultura = new System.Globalization.CultureInfo("es-ES");

        return new DashboardReportSnapshot
        {
            Pendientes = stats?.Pendientes ?? 0,
            AprobadosHoy = stats?.AprobadosHoy ?? 0,
            RechazadosHoy = stats?.RechazadosHoy ?? 0,
            AprobadosSemana = stats?.AprobadosSemana ?? 0,
            RechazadosSemana = stats?.RechazadosSemana ?? 0,
            TotalDocumentos = stats?.Total ?? 0,
            UsuariosActivos = await _context.Usuarios.CountAsync(u => u.Activo, ct),
            ExpedientesActivos = await _context.Expedientes.CountAsync(e => e.Activo, ct),
            PorEstado = porEstado.Select(e => (e.NombreEstado, e.Total)).ToList(),
            AltasMensuales = meses.Select(m =>
            {
                var label = cultura.TextInfo.ToTitleCase(m.ToString("MMM yyyy", cultura));
                var total = altas.FirstOrDefault(a => a.Year == m.Year && a.Month == m.Month)?.Total ?? 0;
                return (label, total);
            }).ToList(),
        };
    }
}
