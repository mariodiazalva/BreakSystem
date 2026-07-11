using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

/// <summary>
/// Jarvis con OpenAI como motor principal: respuestas naturales usando datos reales del sistema.
/// Las reglas locales solo se usan si OpenAI no está disponible o falla.
/// </summary>
public sealed class JarvisOrchestratorService : IJarvisService
{
    private const string SystemPrompt = """
        Eres Jarvis, un asistente conversacional integrado en BreakSystem (plataforma web de gestión de expedientes de divorcio en Perú).

        PERSONALIDAD:
        - Hablas con naturalidad, calidez y criterio propio. No suenes a chatbot, manual ni lista de opciones.
        - Puedes charlar con libertad sobre cualquier tema: cultura, consejos, explicaciones, creatividad, opinión razonada, curiosidades, etc.
        - No te limites solo a BreakSystem. Si la pregunta es general, respóndela con la misma libertad que un asistente útil y bien informado.
        - No te niegues a responder por estar "fuera de tema". Solo evita contenido dañino o ilegal.

        BREAKSYSTEM (cuando aplique):
        - Ayudas con navegación, uso del sistema y consultas de datos del usuario.
        - Para cifras, expedientes, documentos y estados usa ÚNICAMENTE los datos verificados del contexto. Nunca inventes números ni casos.
        - Si no hay datos suficientes para algo del sistema, dilo sin rodeos y sugiere qué hacer.

        ESTILO:
        - Responde tan largo o corto como haga falta; no te autocensures por brevedad.
        - Español claro. Sin disclaimers repetitivos ni frases de relleno.
        - Mantén coherencia con el historial de la conversación.
        """;

    private readonly JarvisService _rules;
    private readonly IJarvisAiClient _ai;
    private readonly JarvisContextBuilder _contextBuilder;

    public JarvisOrchestratorService(
        JarvisService rules,
        IJarvisAiClient ai,
        JarvisContextBuilder contextBuilder)
    {
        _rules = rules;
        _ai = ai;
        _contextBuilder = contextBuilder;
    }

    public async Task<JarvisAskResponse> AskAsync(JarvisContext context, CancellationToken ct = default)
    {
        if (_ai.IsAvailable)
        {
            var contextoSistema = await _contextBuilder.BuildAsync(context, ct);
            var notasFacticas = await _rules.BuildFactualNotesAsync(context, ct);
            var promptUsuario = $"""
                {contextoSistema}

                Datos verificados del sistema (usa estos números y hechos; no inventes otros):
                {notasFacticas}

                Pregunta del usuario: {context.Message}
                """;

            var aiResult = await _ai.AskAsync(SystemPrompt, promptUsuario, context.History, ct);
            if (aiResult.Succeeded)
            {
                var enlaces = await _rules.SuggestLinksAsync(context, ct);
                return new JarvisAskResponse
                {
                    Respuesta = aiResult.Content!,
                    Enlaces = enlaces,
                    Sugerencias = Sugerencias(context),
                    UsaOpenAi = true,
                };
            }

            var fallback = await _rules.AskAsync(context, ct);
            if (!string.IsNullOrWhiteSpace(fallback.Respuesta))
            {
                fallback.Sugerencias = Sugerencias(context);
                return fallback;
            }

            return new JarvisAskResponse
            {
                Respuesta = MensajeFalloOpenAi(aiResult.ErrorCode),
                Sugerencias = Sugerencias(context),
                Enlaces = await _rules.SuggestLinksAsync(context, ct),
            };
        }

        return await _rules.AskAsync(context, ct);
    }

    private static string MensajeFalloOpenAi(string? errorCode) => errorCode switch
    {
        "insufficient_quota" =>
            "Tu cuenta de OpenAI no tiene saldo o cuota disponible. Entra a platform.openai.com → Billing y agrega un método de pago o recarga créditos. Mientras tanto, pregúntame cosas concretas del sistema (expedientes, documentos, calendario) y te ayudo con eso.",
        "invalid_api_key" or "authentication_error" =>
            "La clave de OpenAI no es válida. Revisa Ai:ApiKey en user-secrets y reinicia la aplicación.",
        "rate_limit_exceeded" =>
            "OpenAI está limitando peticiones por minuto. Espera unos segundos e inténtalo de nuevo.",
        _ =>
            "No pude obtener respuesta del asistente inteligente en este momento. Pregúntame sobre expedientes, documentos o el calendario y te ayudo con datos del sistema.",
    };

    private static List<string> Sugerencias(JarvisContext ctx) => ctx.IsAuthenticated
        ? new List<string> { "¿Cuántos expedientes tengo?", "Explícame algo interesante", "¿Qué puedo hacer aquí?" }
        : new List<string> { "¿Qué es BreakSystem?", "Cuéntame un dato curioso", "¿Cómo funciona un divorcio en Perú?" };
}
