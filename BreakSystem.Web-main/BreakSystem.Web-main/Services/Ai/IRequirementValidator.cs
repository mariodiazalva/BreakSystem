using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

public interface IRequirementValidator
{
    Task<RequirementValidationDto> ValidateExpedienteAsync(int idExpediente, CancellationToken ct = default);
}
