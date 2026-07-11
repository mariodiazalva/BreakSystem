namespace BreakSystem.Web.Services.Ai.Dtos;

public sealed class DocumentoAnalisisDto
{
    public bool Exito { get; set; }
    public string? Error { get; set; }
    public string? Resumen { get; set; }
    public string? TipoClasificado { get; set; }
    public OcrExtractedDataDto? DatosExtraidos { get; set; }
    public bool UsaProveedorExterno { get; set; }
    public List<DocumentoAnalisisSeccionDto> Secciones { get; set; } = [];
}

public sealed class DocumentoAnalisisSeccionDto
{
    public string Titulo { get; set; } = string.Empty;
    public List<DocumentoAnalisisItemDto> Items { get; set; } = [];
}

public sealed class DocumentoAnalisisItemDto
{
    public string Etiqueta { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
}
