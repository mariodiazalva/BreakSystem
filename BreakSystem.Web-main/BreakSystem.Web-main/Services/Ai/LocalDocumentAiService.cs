namespace BreakSystem.Web.Services.Ai;

/// <summary>
/// IA local sin proveedor externo: resume y clasifica documentos con reglas
/// sobre el texto extraído (OCR o capa de texto del PDF).
/// </summary>
public sealed class LocalDocumentAiService : IDocumentAiService
{
    public bool IsAvailable => true;

    public bool UsesExternalProvider => false;

    public Task<string?> SummarizeAsync(string documentText, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(documentText))
        {
            return Task.FromResult<string?>(null);
        }

        var secciones = DocumentSummaryFormatter.BuildSecciones(documentText);
        if (secciones.Count > 0)
        {
            return Task.FromResult<string?>(DocumentSummaryFormatter.BuildResumenTexto(documentText, secciones));
        }

        var lineas = documentText
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.Length > 8)
            .Take(8)
            .ToList();

        if (lineas.Count == 0)
        {
            var corto = documentText.Length > 280 ? documentText[..280].Trim() + "…" : documentText.Trim();
            return Task.FromResult<string?>($"Resumen automático:\n{corto}");
        }

        var datos = DocumentFieldParser.Parse(documentText);
        var partes = new List<string>();

        if (!string.IsNullOrWhiteSpace(datos.TipoDocumentoDetectado))
        {
            partes.Add($"Documento identificado como {datos.TipoDocumentoDetectado}.");
        }

        if (!string.IsNullOrWhiteSpace(datos.NombresCompletos))
        {
            partes.Add($"Titular o parte principal: {datos.NombresCompletos}.");
        }

        if (!string.IsNullOrWhiteSpace(datos.Dni))
        {
            partes.Add($"Documento de identidad referenciado: DNI {datos.Dni}.");
        }

        partes.Add("Fragmentos relevantes:");
        foreach (var linea in lineas.Take(4))
        {
            partes.Add($"• {linea}");
        }

        return Task.FromResult<string?>(string.Join("\n", partes));
    }

    public Task<string?> ClassifyDocumentTypeAsync(string documentText, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(documentText))
        {
            return Task.FromResult<string?>(null);
        }

        var datos = DocumentFieldParser.Parse(documentText);
        return Task.FromResult(datos.TipoDocumentoDetectado);
    }
}
