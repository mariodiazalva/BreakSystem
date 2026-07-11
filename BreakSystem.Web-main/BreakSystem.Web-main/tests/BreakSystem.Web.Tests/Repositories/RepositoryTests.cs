using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Repositories;

public class RepositoryTests
{
    private static ApplicationDbContext BuildContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"repo-{Guid.NewGuid()}")
            .Options);

    private static UserSession NewSession(int userId, Guid? sid = null) => new()
    {
        IdUsuario = userId,
        SessionId = sid ?? Guid.NewGuid(),
        CreadoUtc = DateTime.UtcNow,
        UltimoAccesoUtc = DateTime.UtcNow,
    };

    [Fact]
    public async Task AddAsync_ThenSave_PersistsEntity()
    {
        using var ctx = BuildContext();
        var uow = new UnitOfWork(ctx);
        var repo = uow.Repository<UserSession>();

        await repo.AddAsync(NewSession(1));
        var saved = await uow.SaveChangesAsync();

        saved.Should().Be(1);
        (await repo.AnyAsync(s => s.IdUsuario == 1)).Should().BeTrue();
    }

    [Fact]
    public async Task Query_DefaultIsNoTracking()
    {
        using var ctx = BuildContext();
        var repo = new EfRepository<UserSession>(ctx);
        await repo.AddAsync(NewSession(1));
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var entity = await repo.Query().FirstAsync();

        ctx.Entry(entity).State.Should().Be(EntityState.Detached);
    }

    [Fact]
    public async Task Query_WithTracking_TracksEntity()
    {
        using var ctx = BuildContext();
        var repo = new EfRepository<UserSession>(ctx);
        await repo.AddAsync(NewSession(1));
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var entity = await repo.Query(tracking: true).FirstAsync();

        ctx.Entry(entity).State.Should().Be(EntityState.Unchanged);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMatchingEntity()
    {
        using var ctx = BuildContext();
        var repo = new EfRepository<UserSession>(ctx);
        var session = NewSession(7);
        await repo.AddAsync(session);
        await ctx.SaveChangesAsync();

        var found = await repo.GetByIdAsync(session.IdUserSession);

        found.Should().NotBeNull();
        found!.IdUsuario.Should().Be(7);
    }

    [Fact]
    public async Task ListAsync_WithPredicate_FiltersResults()
    {
        using var ctx = BuildContext();
        var repo = new EfRepository<UserSession>(ctx);
        await repo.AddAsync(NewSession(1));
        await repo.AddAsync(NewSession(2));
        await repo.AddAsync(NewSession(2));
        await ctx.SaveChangesAsync();

        var forUser2 = await repo.ListAsync(s => s.IdUsuario == 2);

        forUser2.Should().HaveCount(2);
    }

    [Fact]
    public async Task Remove_ThenSave_DeletesEntity()
    {
        using var ctx = BuildContext();
        var uow = new UnitOfWork(ctx);
        var repo = uow.Repository<UserSession>();
        var session = NewSession(1);
        await repo.AddAsync(session);
        await uow.SaveChangesAsync();

        repo.Remove(session);
        await uow.SaveChangesAsync();

        (await repo.AnyAsync(s => s.IdUserSession == session.IdUserSession)).Should().BeFalse();
    }

    [Fact]
    public void UnitOfWork_Repository_ReturnsSameInstancePerType()
    {
        using var ctx = BuildContext();
        var uow = new UnitOfWork(ctx);

        var first = uow.Repository<UserSession>();
        var second = uow.Repository<UserSession>();

        first.Should().BeSameAs(second);
    }
}
