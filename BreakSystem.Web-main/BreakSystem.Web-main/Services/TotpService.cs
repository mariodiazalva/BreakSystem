using System.Security.Cryptography;
using System.Text;

namespace BreakSystem.Web.Services;

/// <summary>
/// TOTP (RFC 6238) sin dependencias externas, compatible con Google Authenticator,
/// Microsoft Authenticator, Authy, etc. El secreto se maneja en Base32 (RFC 4648),
/// que es el formato que esperan las apps de autenticación.
/// </summary>
public class TotpService
{
    public const string Issuer = "BreakSystem";
    private const int StepSeconds = 30;
    private const int Digits = 6;

    /// <summary>Genera un secreto de 160 bits (20 bytes) codificado en Base32.</summary>
    public string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        return Base32Encode(bytes);
    }

    /// <summary>URI <c>otpauth://</c> para enrolar la cuenta en una app de autenticación (vía QR o manual).</summary>
    public string BuildOtpAuthUri(string secretBase32, string account)
    {
        var label = Uri.EscapeDataString($"{Issuer}:{account}");
        var issuer = Uri.EscapeDataString(Issuer);
        return $"otpauth://totp/{label}?secret={secretBase32}&issuer={issuer}&digits={Digits}&period={StepSeconds}&algorithm=SHA1";
    }

    /// <summary>Valida un código contra el secreto, tolerando ±<paramref name="window"/> pasos de desfase de reloj.</summary>
    public bool Verify(string? secretBase32, string? code, int window = 1)
    {
        if (string.IsNullOrWhiteSpace(secretBase32) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var normalized = new string(code.Where(char.IsDigit).ToArray());
        if (normalized.Length != Digits)
        {
            return false;
        }

        byte[] key;
        try
        {
            key = Base32Decode(secretBase32);
        }
        catch
        {
            return false;
        }

        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepSeconds;
        for (var offset = -window; offset <= window; offset++)
        {
            var expected = ComputeCode(key, counter + offset, Digits);
            if (FixedTimeEquals(expected, normalized))
            {
                return true;
            }
        }

        return false;
    }

    internal static string ComputeCode(byte[] key, long counter, int digits = 6)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        using var hmac = new HMACSHA1(key);
        Span<byte> hash = stackalloc byte[20];
        hmac.TryComputeHash(counterBytes, hash, out _);

        var offset = hash[^1] & 0x0f;
        var binary =
            ((hash[offset] & 0x7f) << 24) |
            ((hash[offset + 1] & 0xff) << 16) |
            ((hash[offset + 2] & 0xff) << 8) |
            (hash[offset + 3] & 0xff);

        var otp = binary % (int)Math.Pow(10, digits);
        return otp.ToString().PadLeft(digits, '0');
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
    }

    // ─── Base32 (RFC 4648, sin relleno) ─────────────────────────────────────
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Base32Encode(byte[] data)
    {
        if (data.Length == 0) return string.Empty;

        var sb = new StringBuilder((data.Length + 4) / 5 * 8);
        int buffer = data[0];
        int next = 1;
        int bitsLeft = 8;

        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer = (buffer << 8) | (data[next++] & 0xff);
                    bitsLeft += 8;
                }
                else
                {
                    var pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }

            var index = (buffer >> (bitsLeft - 5)) & 0x1f;
            bitsLeft -= 5;
            sb.Append(Base32Alphabet[index]);
        }

        return sb.ToString();
    }

    public static byte[] Base32Decode(string input)
    {
        var clean = input.TrimEnd('=').ToUpperInvariant().Replace(" ", string.Empty);
        if (clean.Length == 0) return Array.Empty<byte>();

        var output = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (var c in clean)
        {
            var value = Base32Alphabet.IndexOf(c);
            if (value < 0)
            {
                throw new FormatException($"Carácter Base32 no válido: '{c}'.");
            }

            buffer = (buffer << 5) | value;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xff));
                bitsLeft -= 8;
            }
        }

        return output.ToArray();
    }
}
