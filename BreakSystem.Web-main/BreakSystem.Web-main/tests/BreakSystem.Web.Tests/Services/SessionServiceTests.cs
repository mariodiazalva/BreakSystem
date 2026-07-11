using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class SessionServiceTests
{
    private const int UserId = 1;
    private const int OtherUserId = 2;

    private static ApplicationDbContext BuildContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"sessions-{Guid.NewGuid()}")
            .Options);

    [Fact]
    public async Task Create_ThenIsActive_ReturnsTrue()
    {
        using var ctx = BuildContext();
        var sut = new SessionService(ctx);

        var sid = await sut.CreateAsync(UserId, "1.1.1.1", "Chrome");

        (await sut.IsActiveAsync(sid)).Should().BeTrue();
    }

    [Fact]
    public async Task Revoke_MakesSessionInactive()
    {
        using var ctx = BuildContext();
        var sut = new SessionService(ctx);
        var sid = await sut.CreateAsync(UserId, "1.1.1.1", "Chrome");

        await sut.RevokeAsync(sid, UserId);

        (await sut.IsActiveAsync(sid)).Should().BeFalse();
    }

    [Fact]
    public async Task Revoke_OtherUserCannotRevoke()
    {
        using var ctx = BuildContext();
        var sut = new SessionService(ctx);
        var sid = await sut.CreateAsync(UserId, "1.1.1.1", "Chrome");

        await sut.RevokeAsync(sid, OtherUserId); // usuario equivocado

        (await sut.IsActiveAsync(sid)).Should().BeTrue();
    }

    [Fact]
    public async Task RevokeAllExcept_KeepsCurrentRevokesRest()
    {
        using var ctx = BuildContext();
        var sut = new SessionService(ctx);
        var current = await sut.CreateAsync(UserId, "1.1.1.1", "A");
        var other1 = await sut.CreateAsync(UserId, "2.2.2.2", "B");
        var other2 = await sut.CreateAsync(UserId, "3.3.3.3", "C");

        await sut.RevokeAllExceptAsync(UserId, current);

        (await sut.IsActiveAsync(current)).Should().BeTrue();
        (await sut.IsActiveAsync(other1)).Should().BeFalse();
        (await sut.IsActiveAsync(other2)).Should().BeFalse();
    }

    [Fact]
    public async Task GetActive_ReturnsOnlyActiveOfUser()
    {
        using var ctx = BuildContext();
        var sut = new SessionService(ctx);
        var a = await sut.CreateAsync(UserId, "1.1.1.1", "A");
        var b = await sut.CreateAsync(UserId, "2.2.2.2", "B");
        await sut.CreateAsync(OtherUserId, "9.9.9.9", "Z");
        await sut.RevokeAsync(b, UserId);

        var active = await sut.GetActiveAsync(UserId);

        active.Should().HaveCount(1);
        active[0].SessionId.Should().Be(a);
    }

    [Fact]
    public async Task Touch_UpdatesLastAccess()
    {
        using var ctx = BuildContext();
        var sut = new SessionService(ctx);
        var sid = await sut.CreateAsync(UserId, "1.1.1.1", "A");
        var before = (await sut.GetActiveAsync(UserId))[0].UltimoAccesoUtc;

        await Task.Delay(10);
        await sut.TouchAsync(sid, "5.5.5.5");

        var session = (await sut.GetActiveAsync(UserId))[0];
        session.UltimoAccesoUtc.Should().BeOnOrAfter(before);
        session.IpAddress.Should().Be("5.5.5.5");
    }
}
