using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class AccountLockoutServiceTests
{
    private static (ApplicationDbContext ctx, Usuario user) Build()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"lockout-{Guid.NewGuid()}")
            .Options;
        var ctx = new ApplicationDbContext(options);
        var user = new Usuario
        {
            Nombre = "U", Correo = "u@local", IdRol = 1, Activo = true,
            FechaCreacion = DateTime.UtcNow, PasswordHash = "x"
        };
        ctx.Usuarios.Add(user);
        ctx.SaveChanges();
        return (ctx, user);
    }

    private static AccountLockoutService Sut(ApplicationDbContext ctx) =>
        new(ctx, NullLogger<AccountLockoutService>.Instance);

    [Fact]
    public void IsLockedOut_NoLockout_ReturnsFalse()
    {
        var (ctx, user) = Build();
        using (ctx)
        {
            Sut(ctx).IsLockedOut(user, out var remaining).Should().BeFalse();
            remaining.Should().Be(TimeSpan.Zero);
        }
    }

    [Fact]
    public async Task RegisterFailure_BelowThreshold_IncrementsCounterOnly()
    {
        var (ctx, user) = Build();
        using (ctx)
        {
            var sut = Sut(ctx);
            await sut.RegisterFailureAsync(user);
            await sut.RegisterFailureAsync(user);

            user.AccessFailedCount.Should().Be(2);
            user.LockoutEndUtc.Should().BeNull();
            sut.IsLockedOut(user, out _).Should().BeFalse();
        }
    }

    [Fact]
    public async Task RegisterFailure_AtThreshold_LocksAndResetsCounter()
    {
        var (ctx, user) = Build();
        using (ctx)
        {
            var sut = Sut(ctx);
            for (var i = 0; i < AccountLockoutService.MaxFailedAttempts; i++)
            {
                await sut.RegisterFailureAsync(user);
            }

            sut.IsLockedOut(user, out var remaining).Should().BeTrue();
            remaining.Should().BeGreaterThan(TimeSpan.Zero);
            remaining.Should().BeLessThanOrEqualTo(AccountLockoutService.LockoutDuration);
            user.AccessFailedCount.Should().Be(0); // se reinicia tras bloquear
        }
    }

    [Fact]
    public async Task Reset_ClearsCounterAndLockout()
    {
        var (ctx, user) = Build();
        using (ctx)
        {
            var sut = Sut(ctx);
            for (var i = 0; i < AccountLockoutService.MaxFailedAttempts; i++)
            {
                await sut.RegisterFailureAsync(user);
            }
            sut.IsLockedOut(user, out _).Should().BeTrue();

            await sut.ResetAsync(user);

            sut.IsLockedOut(user, out _).Should().BeFalse();
            user.AccessFailedCount.Should().Be(0);
            user.LockoutEndUtc.Should().BeNull();
        }
    }

    [Fact]
    public async Task RegisterFailure_AfterExpiredLockout_StartsFresh()
    {
        var (ctx, user) = Build();
        using (ctx)
        {
            user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(-1); // bloqueo ya expirado
            user.AccessFailedCount = 0;
            await ctx.SaveChangesAsync();

            await Sut(ctx).RegisterFailureAsync(user);

            user.LockoutEndUtc.Should().BeNull();
            user.AccessFailedCount.Should().Be(1);
        }
    }

    [Fact]
    public void IsLockedOut_ExpiredLockout_ReturnsFalse()
    {
        var (ctx, user) = Build();
        using (ctx)
        {
            user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(-5);
            Sut(ctx).IsLockedOut(user, out _).Should().BeFalse();
        }
    }
}
