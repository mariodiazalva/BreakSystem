using BreakSystem.Web.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Models;

public class PagedListTests
{
    private class SampleEntity
    {
        public int Id { get; set; }
        public int Orden { get; set; }
    }

    private class SampleContext : DbContext
    {
        public SampleContext(DbContextOptions<SampleContext> options) : base(options) { }
        public DbSet<SampleEntity> Items => Set<SampleEntity>();
    }

    private static SampleContext BuildContext(int count)
    {
        var options = new DbContextOptionsBuilder<SampleContext>()
            .UseInMemoryDatabase($"paged-{Guid.NewGuid()}")
            .Options;

        var ctx = new SampleContext(options);
        ctx.Items.AddRange(Enumerable.Range(1, count).Select(i => new SampleEntity { Id = i, Orden = i }));
        ctx.SaveChanges();
        return ctx;
    }

    [Fact]
    public async Task CreateAsync_FirstPage_ReturnsPageSizeItems()
    {
        using var ctx = BuildContext(53);

        var page = await PagedList<SampleEntity>.CreateAsync(ctx.Items.OrderBy(x => x.Orden), 1, 15);

        page.Items.Should().HaveCount(15);
        page.TotalCount.Should().Be(53);
        page.TotalPages.Should().Be(4);
        page.HasPrevious.Should().BeFalse();
        page.HasNext.Should().BeTrue();
        page.Items.First().Orden.Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_LastPage_ReturnsRemainder()
    {
        using var ctx = BuildContext(53);

        var page = await PagedList<SampleEntity>.CreateAsync(ctx.Items.OrderBy(x => x.Orden), 4, 15);

        page.Items.Should().HaveCount(8);
        page.HasNext.Should().BeFalse();
        page.HasPrevious.Should().BeTrue();
        page.Items.Last().Orden.Should().Be(53);
    }

    [Fact]
    public async Task CreateAsync_PageBelowOne_IsClampedToOne()
    {
        using var ctx = BuildContext(10);

        var page = await PagedList<SampleEntity>.CreateAsync(ctx.Items.OrderBy(x => x.Orden), -5, 5);

        page.Page.Should().Be(1);
        page.Items.First().Orden.Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_PageSizeIsCappedAt200()
    {
        using var ctx = BuildContext(10);

        var page = await PagedList<SampleEntity>.CreateAsync(ctx.Items.OrderBy(x => x.Orden), 1, 9999);

        page.PageSize.Should().Be(200);
        page.Items.Should().HaveCount(10);
    }

    [Fact]
    public async Task CreateAsync_Empty_ReturnsNoItems()
    {
        using var ctx = BuildContext(0);

        var page = await PagedList<SampleEntity>.CreateAsync(ctx.Items.OrderBy(x => x.Orden), 1, 15);

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        page.TotalPages.Should().Be(0);
        page.HasNext.Should().BeFalse();
        page.HasPrevious.Should().BeFalse();
    }
}
