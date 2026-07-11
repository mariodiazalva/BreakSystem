namespace BreakSystem.Web.Services.Ai.Dtos;

public sealed class OcrExtractedDataDto
{
    public string? NombresCompletos { get; set; }
    public string? Dni { get; set; }
    public DateOnly? FechaNacimiento { get; set; }
    public DateOnly? FechaMatrimonio { get; set; }
    public string? Direccion { get; set; }
    public string? TipoDocumentoDetectado { get; set; }
    public double Confianza { get; set; }
    public string TextoCrudo { get; set; } = string.Empty;
}

public sealed class OcrExtractResultDto
{
    public bool Exito { get; set; }
    public string? Error { get; set; }
    public OcrExtractedDataDto Datos { get; set; } = new();
}
