using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class PasswordResetServiceTests
{
    private const string Email = "user@local";

    private static ApplicationDbContext BuildContext(out int userId, bool activo = true)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"reset-{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        var ctx = new ApplicationDbContext(options);
        var hasher = new PasswordHasher<Usuario>();
        var user = new Usuario
        {
            Nombre = "Usuario Prueba",
            Correo = Email,
            IdRol = 1,
            Activo = activo,
            FechaCreacion = DateTime.UtcNow,
            PasswordHash = string.Empty
        };
        user.PasswordHash = hasher.HashPassword(user, "OldPassw0rd");
        ctx.Usuarios.Add(user);
        ctx.SaveChanges();
        userId = user.IdUsuario;
        return ctx;
    }

    private static PasswordResetService Sut(ApplicationDbContext ctx) =>
        new(ctx, NullLogger<PasswordResetService>.Instance);

    [Fact]
    public async Task CreateToken_UnknownEmail_ReturnsNull()
    {
        using var ctx = BuildContext(out _);
        var token = await Sut(ctx).CreateTokenAsync("ghost@local", "1.1.1.1");
        token.Should().BeNull();
    }

    [Fact]
    public async Task CreateToken_InactiveUser_ReturnsNull()
    {
        using var ctx = BuildContext(out _, activo: false);
        var token = await Sut(ctx).CreateTokenAsync(Email, "1.1.1.1");
        token.Should().BeNull();
    }

    [Fact]
    public async Task CreateToken_ActiveUser_StoresHashNotRawToken()
    {
        using var ctx = BuildContext(out var userId);

        var token = await Sut(ctx).CreateTokenAsync(Email, "1.1.1.1");

        token.Should().NotBeNullOrWhiteSpace();
        var stored = await ctx.PasswordResetTokens.SingleAsync();
        stored.IdUsuario.Should().Be(userId);
        stored.TokenHash.Should().NotBe(token);                          // nunca se guarda en claro
        stored.TokenHash.Should().Be(PasswordResetService.HashToken(token!));
        stored.TokenHash.Should().HaveLength(64);                        // SHA-256 hex
    }

    [Fact]
    public async Task CreateToken_InvalidatesPreviousUnusedTokens()
    {
        using var ctx = BuildContext(out _);
        var sut = Sut(ctx);

        var first = await sut.CreateTokenAsync(Email, "1.1.1.1");
        var second = await sut.CreateTokenAsync(Email, "1.1.1.1");

        (await sut.IsTokenValidAsync(Email, first!)).Should().BeFalse();
        (await sut.IsTokenValidAsync(Email, second!)).Should().BeTrue();
    }

    [Fact]
    public async Task IsTokenValid_WrongToken_ReturnsFalse()
    {
        using var ctx = BuildContext(out _);
        var sut = Sut(ctx);
        await sut.CreateTokenAsync(Email, "1.1.1.1");

        (await sut.IsTokenValidAsync(Email, "no-es-el-token")).Should().BeFalse();
    }

    [Fact]
    public async Task Reset_ValidToken_ChangesPasswordAndIsSingleUse()
    {
        using var ctx = BuildContext(out var userId);
        var sut = Sut(ctx);
        var token = await sut.CreateTokenAsync(Email, "1.1.1.1");

        var result = await sut.ResetAsync(Email, token!, "NewStr0ngPass");

        result.Succeeded.Should().BeTrue();

        var user = await ctx.Usuarios.FindAsync(userId);
        new PasswordHasher<Usuario>()
            .VerifyHashedPassword(user!, user!.PasswordHash, "NewStr0ngPass")
            .Should().Be(PasswordVerificationResult.Success);

        // Single-use: el mismo token ya no debe volver a funcionar.
        (await sut.IsTokenValidAsync(Email, token!)).Should().BeFalse();
        var second = await sut.ResetAsync(Email, token!, "AnotherPass9");
        second.Outcome.Should().Be(PasswordResetOutcome.InvalidToken);
    }

    [Fact]
    public async Task Reset_WeakPassword_RejectedAndPasswordUnchanged()
    {
        using var ctx = BuildContext(out var userId);
        var sut = Sut(ctx);
        var token = await sut.CreateTokenAsync(Email, "1.1.1.1");

        var result = await sut.ResetAsync(Email, token!, "weak");

        result.Outcome.Should().Be(PasswordResetOutcome.WeakPassword);
        result.Errors.Should().NotBeNullOrEmpty();

        var user = await ctx.Usuarios.FindAsync(userId);
        new PasswordHasher<Usuario>()
            .VerifyHashedPassword(user!, user!.PasswordHash, "OldPassw0rd")
            .Should().Be(PasswordVerificationResult.Success);

        // El token sigue siendo válido porque el reseteo no se completó.
        (await sut.IsTokenValidAsync(Email, token!)).Should().BeTrue();
    }

    [Fact]
    public async Task Reset_ExpiredToken_ReturnsInvalid()
    {
        using var ctx = BuildContext(out var userId);
        var rawToken = "manual-expired-token";
        ctx.PasswordResetTokens.Add(new PasswordResetToken
        {
            IdUsuario = userId,
            TokenHash = PasswordResetService.HashToken(rawToken),
            CreadoUtc = DateTime.UtcNow.AddHours(-3),
            ExpiraUtc = DateTime.UtcNow.AddHours(-2),
            UsadoUtc = null
        });
        await ctx.SaveChangesAsync();

        var result = await Sut(ctx).ResetAsync(Email, rawToken, "NewStr0ngPass");

        result.Outcome.Should().Be(PasswordResetOutcome.InvalidToken);
    }
}
