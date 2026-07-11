namespace BreakSystem.Web.Services.Auth;

public sealed class JwtOptions
{
    public bool Enabled { get; set; }

    public string Issuer { get; set; } = "BreakSystem";

    public string Audience { get; set; } = "BreakSystem.Api";

    /// <summary>Clave simétrica (mín. 32 caracteres) para firmar tokens HS256.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int ExpiryMinutes { get; set; } = 480;
}
