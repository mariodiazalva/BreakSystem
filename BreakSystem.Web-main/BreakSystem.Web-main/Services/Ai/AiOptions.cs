namespace BreakSystem.Web.Services.Ai;

public sealed class AiOptions
{
    public bool Enabled { get; set; }

    /// <summary><c>OpenAI</c> o vacío (no-op).</summary>
    public string Provider { get; set; } = string.Empty;

    public string? ApiKey { get; set; }

    public string Model { get; set; } = "gpt-4o-mini";

    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
}
