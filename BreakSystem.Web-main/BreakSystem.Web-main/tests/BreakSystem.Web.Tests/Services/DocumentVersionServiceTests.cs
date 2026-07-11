using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Documents;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class DocumentVersionServiceTests
{
    private static ApplicationDbContext BuildContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"docver-{Guid.NewGuid()}")
            .Options);

    [Fact]
    public async Task RecordVersionAsync_IncrementsPerExpedienteAndTipo()
    {
        using var ctx = BuildContext();
        var sut = new DocumentVersionService(new UnitOfWork(ctx));

        var v1 = await sut.RecordVersionAsync(new DocumentVersionRecordRequest(
            1, 2, 10, "a.pdf", "/a.pdf", IdDocumentoPendiente: 100));
        var v2 = await sut.RecordVersionAsync(new DocumentVersionRecordRequest(
            1, 2, 10, "b.pdf", "/b.pdf", IdDocumentoPendiente: 101));

        v1.Should().Be(1);
        v2.Should().Be(2);
        (await ctx.DocumentoVersiones.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task GetHistoryAsync_ReturnsNewestFirst()
    {
        using var ctx = BuildContext();
        var sut = new DocumentVersionService(new UnitOfWork(ctx));
        await sut.RecordVersionAsync(new DocumentVersionRecordRequest(1, 2, 10, "a.pdf", "/a.pdf"));
        await sut.RecordVersionAsync(new DocumentVersionRecordRequest(1, 2, 10, "b.pdf", "/b.pdf"));

        var history = await sut.GetHistoryAsync(1, 2);

        history.Should().HaveCount(2);
        history[0].Version.Should().Be(2);
        history[1].Version.Should().Be(1);
    }
}
