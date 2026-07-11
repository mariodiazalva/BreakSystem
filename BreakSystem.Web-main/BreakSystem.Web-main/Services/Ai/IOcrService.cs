using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

public interface IOcrService
{
    Task<OcrExtractResultDto> ExtractDataAsync(
        Stream fileStream,
        string fileName,
        string? tipoDocumentoHint = null,
        CancellationToken ct = default);
}
