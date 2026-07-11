using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Ai;

/// <summary>Integración con OpenAI (o API compatible) para resumen y clasificación de documentos.</summary>
public sealed class OpenAiDocumentAiService : IDocumentAiService
{
    private readonly HttpClient _http;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiDocumentAiService> _logger;

    public OpenAiDocumentAiService(HttpClient http, IOptions<AiOptions> options, ILogger<OpenAiDocumentAiService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsAvailable =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.ApiKey)
        && string.Equals(_options.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase);

    public bool UsesExternalProvider => IsAvailable;

    public Task<string?> SummarizeAsync(string documentText, CancellationToken ct = default)
        => CompleteAsync(
            "Resume el siguiente documento legal en español (máximo 5 oraciones, tono profesional):",
            documentText,
            ct);

    public Task<string?> ClassifyDocumentTypeAsync(string documentText, CancellationToken ct = default)
        => CompleteAsync(
            "Clasifica el tipo de documento legal peruano más probable. Responde solo con el nombre del tipo (ej. DNI, Acta de matrimonio, Solicitud):",
            documentText,
            ct);

    private async Task<string?> CompleteAsync(string instruction, string documentText, CancellationToken ct)
    {
        if (!IsAvailable || string.IsNullOrWhiteSpace(documentText))
        {
            return null;
        }

        var trimmed = documentText.Length > 12000 ? documentText[..12000] : documentText;

        var payload = new
        {
            model = _options.Model,
            messages = new object[]
            {
                new { role = "system", content = instruction },
                new { role = "user", content = trimmed },
            },
            max_tokens = 400,
            temperature = 0.2,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl.TrimEnd('/')}/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        try
        {
            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("OpenAI respondió {Status}: {Body}", (int)response.StatusCode, body);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString()?.Trim();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error llamando a OpenAI");
            return null;
        }
    }
}
