using BreakSystem.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class FileValidationServiceTests
{
    private readonly FileValidationService _sut = new();

    private static readonly byte[] PdfHeader = { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 }; // %PDF-1.4
    private static readonly byte[] PngHeader = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] JpgHeader = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 };

    private static IFormFile BuildFile(string fileName, string contentType, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "archivo", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    [Fact]
    public void Validate_Null_Fails()
    {
        var result = _sut.Validate(null);
        result.IsValid.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Validate_Empty_Fails()
    {
        var result = _sut.Validate(BuildFile("a.pdf", "application/pdf", Array.Empty<byte>()));
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_ValidPdf_Succeeds()
    {
        var result = _sut.Validate(BuildFile("contrato.pdf", "application/pdf", PdfHeader));
        result.IsValid.Should().BeTrue();
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Validate_ValidPng_Succeeds()
    {
        var result = _sut.Validate(BuildFile("dni.png", "image/png", PngHeader));
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_ValidJpg_Succeeds()
    {
        var result = _sut.Validate(BuildFile("foto.jpg", "image/jpeg", JpgHeader));
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_DisallowedExtension_Fails()
    {
        var result = _sut.Validate(BuildFile("malware.exe", "application/octet-stream", PdfHeader));
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_ExtensionContentMismatch_RenamedFile_Fails()
    {
        // Un .pdf que en realidad contiene bytes PNG debe ser rechazado por la firma binaria.
        var result = _sut.Validate(BuildFile("falso.pdf", "application/pdf", PngHeader));
        result.IsValid.Should().BeFalse();
        result.Error.Should().Contain("no coincide");
    }

    [Fact]
    public void Validate_OverSizeLimit_Fails()
    {
        var big = new byte[FileValidationService.MaxUploadBytes + 1];
        big[0] = 0x25; big[1] = 0x50; big[2] = 0x44; big[3] = 0x46; // %PDF
        var result = _sut.Validate(BuildFile("grande.pdf", "application/pdf", big));
        result.IsValid.Should().BeFalse();
    }
}
