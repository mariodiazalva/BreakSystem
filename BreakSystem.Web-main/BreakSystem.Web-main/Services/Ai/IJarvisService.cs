using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

/// <summary>
/// Asistente conversacional del sistema («Jarvis»). Responde preguntas sobre
/// expedientes, documentos, notificaciones, calendario y uso general del sistema.
/// </summary>
public interface IJarvisService
{
    Task<JarvisAskResponse> AskAsync(JarvisContext context, CancellationToken ct = default);
}
