using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

public interface IJarvisAiClient
{
    bool IsAvailable { get; }

    Task<JarvisAiResult> AskAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<JarvisChatMessage>? history = null,
        CancellationToken ct = default);
}
