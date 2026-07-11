namespace BreakSystem.Web.Services.Ai.Dtos;

public sealed class RequirementValidationDto
{
    public bool Completo { get; set; }
    public string Estado { get; set; } = "Incompleto";
    public IReadOnlyList<string> DocumentosEncontrados { get; set; } = [];
    public IReadOnlyList<string> DocumentosFaltantes { get; set; } = [];
    public string Mensaje { get; set; } = string.Empty;
}
