using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Expedientes;
using BreakSystem.Web.Services.Search;
using BreakSystem.Web.Services.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class GlobalSearchServiceTests
{
    private static async Task<GlobalSearchService> BuildWithExpedientesAsync(params Expediente[] items)
    {
        var ctx = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"globalsearch-{Guid.NewGuid()}")
            .Options);

        ctx.EstadosExpedientes.Add(new EstadosExpediente { IdEstado = 1, NombreEstado = "Activo", OrdenProceso = 1, Activo = true });
        ctx.TiposExpediente.Add(new TipoExpediente { IdTipoExpediente = 1, Nombre = "Divorcio", Activo = true });
        ctx.Expedientes.AddRange(items);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var uow = new UnitOfWork(ctx);
        var query = new ExpedienteQueryService(uow, new DefaultTenantContext());
        return new GlobalSearchService(query);
    }

    [Fact]
    public async Task EmptyQuery_ReturnsNoItems()
    {
        var sut = await BuildWithExpedientesAsync(new Expediente
        {
            CodigoExpediente = "EXP-1",
            IdEstado = 1,
            IdTipoExpediente = 1,
            IdUsuarioCreador = 1,
            FechaRegistro = DateTime.Now,
            Activo = true,
        });

        var result = await sut.SearchAsync(new GlobalSearchFilter { UserId = 1, IsAdmin = true, Query = "  " });

        result.Items.Should().BeEmpty();
        result.HasQuery.Should().BeFalse();
    }

    [Fact]
    public async Task Search_ReturnsMatchingExpedienteLinks()
    {
        var sut = await BuildWithExpedientesAsync(
            new Expediente { CodigoExpediente = "EXP-ALPHA", Descripcion = "uno", IdEstado = 1, IdTipoExpediente = 1, IdUsuarioCreador = 1, FechaRegistro = DateTime.Now, Activo = true },
            new Expediente { CodigoExpediente = "EXP-BETA", Descripcion = "dos", IdEstado = 1, IdTipoExpediente = 1, IdUsuarioCreador = 1, FechaRegistro = DateTime.Now, Activo = true });

        var result = await sut.SearchAsync(new GlobalSearchFilter { UserId = 1, IsAdmin = true, Query = "ALPHA" });

        result.Items.Should().ContainSingle();
        result.Items[0].Title.Should().Be("EXP-ALPHA");
        result.Items[0].Url.Should().Contain("/Expedientes/Details/");
    }
}
