using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Auth;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class JwtTokenServiceTests
{
    private static JwtTokenService CreateSut(bool enabled = true) =>
        new(Options.Create(new JwtOptions
        {
            Enabled = enabled,
            Issuer = "BreakSystem.Test",
            Audience = "BreakSystem.Test.Api",
            SigningKey = "test-signing-key-minimum-32-characters-long",
            ExpiryMinutes = 60,
        }));

    [Fact]
    public void CreateToken_ContainsUserClaims()
    {
        var sut = CreateSut();
        var usuario = new Usuario
        {
            IdUsuario = 42,
            Nombre = "Ana Test",
            Correo = "ana@test.com",
            IdTenant = 1,
        };

        var token = sut.CreateToken(usuario, "Administrador");
        var principal = sut.ValidateToken(token);

        principal.Should().NotBeNull();
        principal!.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value.Should().Be("42");
        principal.FindFirst(System.Security.Claims.ClaimTypes.Email)!.Value.Should().Be("ana@test.com");
        principal.FindFirst("tenant_id")!.Value.Should().Be("1");
        principal.IsInRole("Administrador").Should().BeTrue();
    }

    [Fact]
    public void ValidateToken_RejectsTamperedToken()
    {
        var sut = CreateSut();
        var token = sut.CreateToken(new Usuario
        {
            IdUsuario = 1,
            Nombre = "X",
            Correo = "x@test.com",
            IdTenant = 1,
        }, "Asistente");

        var tampered = token[..^4] + "XXXX";
        sut.ValidateToken(tampered).Should().BeNull();
    }

    [Fact]
    public void IsEnabled_FalseWhenSigningKeyMissing()
    {
        var sut = new JwtTokenService(Options.Create(new JwtOptions { Enabled = true, SigningKey = "" }));
        sut.IsEnabled.Should().BeFalse();
    }
}
