using BreakSystem.Web.Services.Expedientes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BreakSystem.Web.Services.Reportes;

public interface IExpedienteReportService
{
    Task<byte[]?> BuildExpedientePdfAsync(int idExpediente, int userId, bool isAdmin, bool isCliente, CancellationToken ct = default);
}

public sealed class ExpedienteReportService : IExpedienteReportService
{
    private readonly IExpedienteDetailService _detail;

    static ExpedienteReportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public ExpedienteReportService(IExpedienteDetailService detail)
    {
        _detail = detail;
    }

    public async Task<byte[]?> BuildExpedientePdfAsync(int idExpediente, int userId, bool isAdmin, bool isCliente, CancellationToken ct = default)
    {
        var result = await _detail.GetDetailAsync(new ExpedienteDetailRequest
        {
            IdExpediente = idExpediente,
            UserId = userId,
            IsAdmin = isAdmin,
            IsCliente = isCliente,
        }, ct);

        if (result.Error != ExpedienteDetailError.None || result.ViewModel is null)
        {
            return null;
        }

        var vm = result.ViewModel!;
        var e = vm.Expediente;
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
                    col.Item().Text($"Expediente {e.CodigoExpediente}").FontSize(18).SemiBold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Generado: {generado} · BreakSystem").FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Item().Text("Datos generales").FontSize(12).SemiBold();
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(c => { c.RelativeColumn(1); c.RelativeColumn(2); });
                        void Row(string k, string v)
                        {
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(k).SemiBold();
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(v);
                        }
                        Row("Tipo", e.TipoExpediente?.Nombre ?? "—");
                        Row("Estado", e.IdEstadoNavigation?.NombreEstado ?? "—");
                        Row("Registrado", e.FechaRegistro.ToString("dd/MM/yyyy"));
                        Row("Creador", $"{vm.CreadorNombre} ({vm.CreadorCorreo})");
                        if (!string.IsNullOrWhiteSpace(e.Descripcion))
                            Row("Descripción", e.Descripcion);
                        if (e.FechaAudiencia.HasValue)
                            Row("Audiencia", e.FechaAudiencia.Value.ToString("dd/MM/yyyy"));
                    });

                    if (vm.Conyuges.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Cónyuges").FontSize(12).SemiBold();
                        col.Item().PaddingTop(4).Table(t =>
                        {
                            t.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(1); c.RelativeColumn(2); });
                            t.Header(h =>
                            {
                                foreach (var hdr in new[] { "Nombre", "DNI", "Correo" })
                                    h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(hdr).SemiBold();
                            });
                            foreach (var c in vm.Conyuges)
                            {
                                t.Cell().Padding(4).Text(c.Nombres);
                                t.Cell().Padding(4).Text(c.Dni);
                                t.Cell().Padding(4).Text(c.Correo ?? "—");
                            }
                        });
                    }

                    if (vm.DocumentosEnTramite.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Documentos").FontSize(12).SemiBold();
                        col.Item().PaddingTop(4).Table(t =>
                        {
                            t.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(1); c.RelativeColumn(1); });
                            t.Header(h =>
                            {
                                foreach (var hdr in new[] { "Archivo", "Tipo", "Estado" })
                                    h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(hdr).SemiBold();
                            });
                            foreach (var d in vm.DocumentosEnTramite.Take(30))
                            {
                                t.Cell().Padding(4).Text(d.NombreArchivo);
                                t.Cell().Padding(4).Text(d.TipoDocumentoNombre ?? "—");
                                t.Cell().Padding(4).Text(d.Estado);
                            }
                        });
                    }

                    if (vm.Pagos.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Pagos").FontSize(12).SemiBold();
                        col.Item().PaddingTop(4).Table(t =>
                        {
                            t.ColumnsDefinition(c => { c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(1); });
                            t.Header(h =>
                            {
                                foreach (var hdr in new[] { "Fecha", "Tipo", "Monto" })
                                    h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(hdr).SemiBold();
                            });
                            foreach (var p in vm.Pagos)
                            {
                                t.Cell().Padding(4).Text(p.FechaPago.ToString("dd/MM/yyyy"));
                                t.Cell().Padding(4).Text(p.IdTipoPagoNavigation?.Nombre ?? "—");
                                t.Cell().Padding(4).Text($"S/ {p.Monto:N2}");
                            }
                        });
                    }

                    if (vm.Historial.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Historial reciente").FontSize(12).SemiBold();
                        foreach (var h in vm.Historial.Take(15))
                        {
                            col.Item().PaddingTop(2).Text($"{h.Fecha:dd/MM/yyyy HH:mm} · {h.UsuarioNombre}: {h.Accion}").FontSize(9);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("BreakSystem · ").FontSize(8);
                    x.CurrentPageNumber().FontSize(8);
                    x.Span(" / ").FontSize(8);
                    x.TotalPages().FontSize(8);
                });
            });
        });

        return pdf.GeneratePdf();
    }
}
