using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Expedientes;
using BreakSystem.Web.Services.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class ExpedienteCommandServiceTests
{
    private static ApplicationDbContext BuildContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"expcmd-{Guid.NewGuid()}")
            .Options);

    private static async Task<(ExpedienteCommandService Commands, ExpedienteCatalogService Catalog, ApplicationDbContext Ctx)> BuildSutAsync()
    {
        var ctx = BuildContext();
        ctx.EstadosExpedientes.Add(new EstadosExpediente { IdEstado = 1, NombreEstado = "Activo", OrdenProceso = 1, Activo = true });
        ctx.TiposExpediente.Add(new TipoExpediente { IdTipoExpediente = 1, Nombre = "Divorcio", Activo = true });
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var uow = new UnitOfWork(ctx);
        var catalog = new ExpedienteCatalogService(uow);
        var commands = new ExpedienteCommandService(uow, catalog, new DefaultTenantContext());
        return (commands, catalog, ctx);
    }

    [Fact]
    public async Task GenerateCodigoAsync_StartsAt001_WhenEmpty()
    {
        var (sut, _, _) = await BuildSutAsync();
        var year = DateTime.Now.Year;

        var codigo = await sut.GenerateCodigoAsync();

        codigo.Should().Be($"EXP-{year}-001");
    }

    [Fact]
    public async Task GenerateCodigoAsync_UsesNumericMax_NotLexicographic()
    {
        var (sut, _, ctx) = await BuildSutAsync();
        var year = DateTime.Now.Year;
        var prefix = $"EXP-{year}-";
        ctx.Expedientes.AddRange(
            new Expediente { CodigoExpediente = prefix + "009", IdEstado = 1, IdTipoExpediente = 1, IdUsuarioCreador = 1, FechaRegistro = DateTime.Now, Activo = true },
            new Expediente { CodigoExpediente = prefix + "010", IdEstado = 1, IdTipoExpediente = 1, IdUsuarioCreador = 1, FechaRegistro = DateTime.Now, Activo = true });
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var codigo = await sut.GenerateCodigoAsync();

        codigo.Should().Be(prefix + "011");
    }

    [Fact]
    public async Task CreateAsync_PersistsValidExpediente()
    {
        var (sut, _, ctx) = await BuildSutAsync();

        var result = await sut.CreateAsync(new CrearExpedienteCommand
        {
            UserId = 5,
            IdEstado = 1,
            IdTipoExpediente = 1,
            Descripcion = "  Caso prueba  ",
        });

        result.Success.Should().BeTrue();
        result.Entity!.IdUsuarioCreador.Should().Be(5);
        result.Entity.Descripcion.Should().Be("Caso prueba");
        (await ctx.Expedientes.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidEstado()
    {
        var (sut, _, _) = await BuildSutAsync();

        var result = await sut.CreateAsync(new CrearExpedienteCommand
        {
            UserId = 1,
            IdEstado = 99,
            IdTipoExpediente = 1,
        });

        result.Error.Should().Be(ExpedienteCommandError.InvalidEstado);
    }

    [Fact]
    public async Task UpdateAsync_ForbidsNonOwner()
    {
        var (sut, _, ctx) = await BuildSutAsync();
        ctx.Expedientes.Add(new Expediente
        {
            CodigoExpediente = "EXP-2026-001",
            IdEstado = 1,
            IdTipoExpediente = 1,
            IdUsuarioCreador = 1,
            FechaRegistro = DateTime.Now,
            Activo = true,
        });
        await ctx.SaveChangesAsync();
        var id = ctx.Expedientes.Single().IdExpediente;
        ctx.ChangeTracker.Clear();

        var result = await sut.UpdateAsync(new ActualizarExpedienteCommand
        {
            IdExpediente = id,
            UserId = 2,
            IsAdmin = false,
            IdEstado = 1,
            IdTipoExpediente = 1,
        });

        result.Error.Should().Be(ExpedienteCommandError.Forbidden);
    }

    [Fact]
    public async Task UpdateAsync_AllowsAdminToEditAny()
    {
        var (sut, _, ctx) = await BuildSutAsync();
        ctx.Expedientes.Add(new Expediente
        {
            CodigoExpediente = "EXP-2026-001",
            IdEstado = 1,
            IdTipoExpediente = 1,
            IdUsuarioCreador = 1,
            Descripcion = "Antes",
            FechaRegistro = DateTime.Now,
            Activo = true,
        });
        await ctx.SaveChangesAsync();
        var id = ctx.Expedientes.Single().IdExpediente;
        ctx.ChangeTracker.Clear();

        var result = await sut.UpdateAsync(new ActualizarExpedienteCommand
        {
            IdExpediente = id,
            UserId = 99,
            IsAdmin = true,
            IdEstado = 1,
            IdTipoExpediente = 1,
            Descripcion = "Después",
        });

        result.Success.Should().BeTrue();
        result.Entity!.Descripcion.Should().Be("Después");
    }
}
