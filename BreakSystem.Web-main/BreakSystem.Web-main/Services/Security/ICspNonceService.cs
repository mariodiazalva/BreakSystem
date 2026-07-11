using System.Security.Cryptography;

namespace BreakSystem.Web.Services.Security;

public interface ICspNonceService
{
    string Nonce { get; }
}

public sealed class CspNonceService : ICspNonceService
{
    public string Nonce { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
}
