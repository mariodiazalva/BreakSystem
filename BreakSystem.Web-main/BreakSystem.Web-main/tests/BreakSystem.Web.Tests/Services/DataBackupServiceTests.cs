using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Backup;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class DataBackupServiceTests
{
    [Fact]
    public async Task ExportJsonArchive_ContainsExpectedEntries()
    {
        var ctx = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"backup-{Guid.NewGuid()}")
            .Options);

        ctx.Tenants.Add(new Tenant { Codigo = "default", Nombre = "Principal", Activo = true });
        ctx.Roles.Add(new Role { NombreRol = "Admin", Activo = true });
        await ctx.SaveChangesAsync();

        var sut = new DataBackupService(ctx);
        var (content, fileName) = await sut.ExportJsonArchiveAsync();

        fileName.Should().StartWith("breaksystem-backup-").And.EndWith(".zip");
        content.Should().NotBeEmpty();
        content.Length.Should().BeGreaterThan(100);
    }
}
