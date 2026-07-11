namespace BreakSystem.Web.Services.Ai.Dtos;

/// <summary>Resultado de una llamada al modelo de Jarvis.</summary>
public sealed class JarvisAiResult
{
    public string? Content { get; init; }

    public string? ErrorCode { get; init; }

    public bool Succeeded => !string.IsNullOrWhiteSpace(Content);
}
public class JarvisChatMessage
{
    public string Role { get; set; } = "user";

    public string Content { get; set; } = string.Empty;
}

/// <summary>Petición del chat de Jarvis enviada desde el widget flotante.</summary>
public class JarvisAskRequest
{
    public string Message { get; set; } = string.Empty;

    /// <summary>Ruta actual del navegador (p.ej. /Expedientes/Details/3) para dar contexto.</summary>
    public string? Path { get; set; }

    /// <summary>Turnos anteriores de la conversación (máx. ~10 pares).</summary>
    public List<JarvisChatMessage>? History { get; set; }
}

/// <summary>Enlace sugerido que el chat muestra como botón.</summary>
public class JarvisLink
{
    public string Texto { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;
}

/// <summary>Respuesta de Jarvis: texto + enlaces + sugerencias de seguimiento.</summary>
public class JarvisAskResponse
{
    public string Respuesta { get; set; } = string.Empty;

    public List<JarvisLink> Enlaces { get; set; } = new();

    public List<string> Sugerencias { get; set; } = new();

    public bool UsaOpenAi { get; set; }

    /// <summary>Indica que las reglas no resolvieron la pregunta y se debe intentar OpenAI o un plan B.</summary>
    public bool IntentarOpenAi { get; set; }
}

/// <summary>Contexto del usuario que pregunta (resuelto desde los claims en el controlador).</summary>
public class JarvisContext
{
    public bool IsAuthenticated { get; set; }

    public int? UserId { get; set; }

    public string? UserName { get; set; }

    public bool IsAdmin { get; set; }

    public bool IsStaff { get; set; }

    public bool IsCliente { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Path { get; set; }

    public IReadOnlyList<JarvisChatMessage> History { get; set; } = Array.Empty<JarvisChatMessage>();
}
