using Microsoft.AspNetCore.Http;

namespace BreakSystem.Web.Services;

/// <summary>
/// Centraliza la validación de archivos subidos: extensión, content-type y
/// firma binaria (magic numbers) para mitigar archivos renombrados.
/// </summary>
public class FileValidationService
{
    public const long MaxUploadBytes = 10L * 1024 * 1024;

    public static readonly IReadOnlySet<string> AllowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png"
    };

    public static readonly IReadOnlySet<string> AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/jpeg", "image/png"
    };

    private static readonly byte[] PdfSignature = new byte[] { 0x25, 0x50, 0x44, 0x46 };          // %PDF
    private static readonly byte[] PngSignature = new byte[] { 0x89, 0x50, 0x4E, 0x47 };          // .PNG
    private static readonly byte[] JpgSignature = new byte[] { 0xFF, 0xD8, 0xFF };

    public ValidationResult Validate(IFormFile? file)
    {
        if (file is null || file.Length <= 0)
        {
            return ValidationResult.Fail("El archivo está vacío.");
        }

        if (file.Length > MaxUploadBytes)
        {
            return ValidationResult.Fail("El archivo excede el tamaño máximo permitido (10 MB).");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return ValidationResult.Fail("Tipo de archivo no permitido. Use PDF, JPG o PNG.");
        }

        if (!string.IsNullOrWhiteSpace(file.ContentType) && !AllowedContentTypes.Contains(file.ContentType))
        {
            return ValidationResult.Fail("Tipo de contenido no permitido.");
        }

        if (!HasValidSignature(file, ext))
        {
            return ValidationResult.Fail("El contenido del archivo no coincide con la extensión declarada.");
        }

        return ValidationResult.Ok();
    }

    private static bool HasValidSignature(IFormFile file, string ext)
    {
        try
        {
            using var stream = file.OpenReadStream();
            Span<byte> head = stackalloc byte[8];
            var read = stream.Read(head);
            if (read < 3) return false;

            return ext.ToLowerInvariant() switch
            {
                ".pdf"           => StartsWith(head[..read], PdfSignature),
                ".png"           => StartsWith(head[..read], PngSignature),
                ".jpg" or ".jpeg" => StartsWith(head[..read], JpgSignature),
                _ => false
            };
        }
        catch
        {
            return false;
        }
    }

    private static bool StartsWith(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        if (haystack.Length < needle.Length) return false;
        return haystack[..needle.Length].SequenceEqual(needle);
    }

    public readonly record struct ValidationResult(bool IsValid, string? Error)
    {
        public static ValidationResult Ok() => new(true, null);
        public static ValidationResult Fail(string error) => new(false, error);
    }
}
