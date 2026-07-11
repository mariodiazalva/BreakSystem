using System.Text;
using System.Text.RegularExpressions;
using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

internal static class DocumentSummaryFormatter
{
    private static readonly (string Pattern, string Label)[] KpiPatterns =
    [
        (@"Documentos\s+pendientes\s+(\d+)", "Documentos pendientes"),
        (@"Aprobados\s+hoy\s+(\d+)", "Aprobados hoy"),
        (@"Rechazados\s+hoy\s+(\d+)", "Rechazados hoy"),
        (@"Aprobados\s+semana\s+(\d+)", "Aprobados semana"),
        (@"Rechazados\s+semana\s+(\d+)", "Rechazados semana"),
        (@"Total\s+documentos\s+(\d+)", "Total documentos"),
        (@"Usuarios\s+activos\s+(\d+)", "Usuarios activos"),
        (@"Usuarios\s+acvos\s+(\d+)", "Usuarios activos"),
        (@"Expedientes\s+activos\s+(\d+)", "Expedientes activos"),
        (@"Expedientes\s+acvos\s+(\d+)", "Expedientes activos"),
    ];

    private static readonly (string Pattern, string Label)[] EstadoPatterns =
    [
        (@"(?:Activo|Acvo)\s+(\d+)", "Activo"),
        (@"En\s+proceso\s+(\d+)", "En proceso"),
        (@"Cerrado\s+(\d+)", "Cerrado"),
        (@"Archivado\s+(\d+)", "Archivado"),
    ];

    public static List<DocumentoAnalisisSeccionDto> BuildSecciones(string texto)
    {
        var normalizado = DocumentTextNormalizer.Normalize(texto);
        var secciones = new List<DocumentoAnalisisSeccionDto>();

        var kpis = ExtraerPorPatrones(normalizado, KpiPatterns);
        if (kpis.Count > 0)
        {
            secciones.Add(new DocumentoAnalisisSeccionDto
            {
                Titulo = "Indicadores operativos",
                Items = kpis,
            });
        }

        var estados = ExtraerPorPatrones(normalizado, EstadoPatterns);
        if (estados.Count > 0)
        {
            secciones.Add(new DocumentoAnalisisSeccionDto
            {
                Titulo = "Expedientes por estado",
                Items = estados,
            });
        }

        var meses = ExtraerAltasMensuales(normalizado);
        if (meses.Count > 0)
        {
            secciones.Add(new DocumentoAnalisisSeccionDto
            {
                Titulo = "Altas mensuales (6 meses)",
                Items = meses,
            });
        }

        if (secciones.Count == 0)
        {
            var lineas = normalizado
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(l => l.Length >= 12)
                .Take(8)
                .Select(l => new DocumentoAnalisisItemDto { Etiqueta = l, Valor = string.Empty })
                .ToList();

            if (lineas.Count > 0)
            {
                secciones.Add(new DocumentoAnalisisSeccionDto
                {
                    Titulo = "Contenido principal",
                    Items = lineas,
                });
            }
        }

        return secciones;
    }

    public static string BuildResumenTexto(string texto, IReadOnlyList<DocumentoAnalisisSeccionDto> secciones)
    {
        if (secciones.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        var titulo = ExtraerTitulo(texto);
        if (!string.IsNullOrWhiteSpace(titulo))
        {
            sb.AppendLine(titulo);
        }

        var generado = ExtraerGenerado(texto);
        if (!string.IsNullOrWhiteSpace(generado))
        {
            sb.AppendLine($"Generado: {generado}");
            sb.AppendLine();
        }

        foreach (var seccion in secciones)
        {
            sb.AppendLine(seccion.Titulo);
            foreach (var item in seccion.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Valor))
                {
                    sb.AppendLine($"• {item.Etiqueta}");
                }
                else
                {
                    sb.AppendLine($"• {item.Etiqueta}: {item.Valor}");
                }
            }
            sb.AppendLine();
        }

        return sb.ToString().Trim();
    }

    private static List<DocumentoAnalisisItemDto> ExtraerPorPatrones(
        string texto,
        (string Pattern, string Label)[] patrones)
    {
        var items = new List<DocumentoAnalisisItemDto>();
        foreach (var (pattern, label) in patrones)
        {
            var match = Regex.Match(texto, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                items.Add(new DocumentoAnalisisItemDto
                {
                    Etiqueta = label,
                    Valor = match.Groups[1].Value,
                });
            }
        }

        return items;
    }

    private static List<DocumentoAnalisisItemDto> ExtraerAltasMensuales(string texto)
    {
        var items = new List<DocumentoAnalisisItemDto>();
        foreach (Match match in Regex.Matches(
                     texto,
                     @"\b(Ene|Feb|Mar|Abr|May|Jun|Jul|Ago|Sep|Oct|Nov|Dic)\s+(\d{4})\s+(\d+)\b",
                     RegexOptions.IgnoreCase))
        {
            items.Add(new DocumentoAnalisisItemDto
            {
                Etiqueta = $"{match.Groups[1].Value} {match.Groups[2].Value}",
                Valor = match.Groups[3].Value,
            });
        }

        return items;
    }

    private static string? ExtraerTitulo(string texto)
    {
        var match = Regex.Match(texto, @"BreakSystem\s*[—\-]\s*Informe\s+ejecutivo", RegexOptions.IgnoreCase);
        return match.Success ? "BreakSystem — Informe ejecutivo" : null;
    }

    private static string? ExtraerGenerado(string texto)
    {
        var match = Regex.Match(texto, @"Generado:\s*(\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2})", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }
}
