using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BreakSystem.Web.Services.Ai.Dtos;
using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Ai;

/// <summary>Cliente OpenAI para respuestas conversacionales de Jarvis.</summary>
public sealed class OpenAiJarvisClient : IJarvisAiClient
{
    private readonly HttpClient _http;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiJarvisClient> _logger;

    public OpenAiJarvisClient(HttpClient http, IOptions<AiOptions> options, ILogger<OpenAiJarvisClient> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsAvailable =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.ApiKey)
        && string.Equals(_options.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase);

    public async Task<JarvisAiResult> AskAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<JarvisChatMessage>? history = null,
        CancellationToken ct = default)
    {
        if (!IsAvailable || string.IsNullOrWhiteSpace(userMessage))
        {
            return new JarvisAiResult { ErrorCode = "not_configured" };
        }

        var messages = new List<object> { new { role = "system", content = systemPrompt } };
        if (history is not null)
        {
            foreach (var turn in history)
            {
                var role = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "assistant"
                    : "user";
                if (string.IsNullOrWhiteSpace(turn.Content))
                {
                    continue;
                }

                messages.Add(new { role, content = turn.Content.Trim() });
            }
        }

        messages.Add(new { role = "user", content = userMessage });

        var payload = new
        {
            model = _options.Model,
            messages,
            max_tokens = 2048,
            temperature = 0.85,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl.TrimEnd('/')}/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        try
        {
            using var response = await _http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("OpenAI Jarvis respondió {Status}: {Body}", (int)response.StatusCode, body);
                return new JarvisAiResult { ErrorCode = ParseErrorCode(body) ?? $"http_{(int)response.StatusCode}" };
            }

            using var doc = JsonDocument.Parse(body);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString()?.Trim();

            return string.IsNullOrWhiteSpace(content)
                ? new JarvisAiResult { ErrorCode = "empty_response" }
                : new JarvisAiResult { Content = content };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error llamando a OpenAI para Jarvis");
            return new JarvisAiResult { ErrorCode = "network_error" };
        }
    }

    private static string? ParseErrorCode(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("code", out var code))
            {
                return code.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}
