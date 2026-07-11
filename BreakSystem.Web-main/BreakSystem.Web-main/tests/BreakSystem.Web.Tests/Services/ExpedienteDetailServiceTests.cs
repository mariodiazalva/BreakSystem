using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Expedientes;
using BreakSystem.Web.Services.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class ExpedienteDetailServiceTests
{
    private static ApplicationDbContext BuildContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"expdetail-{Guid.NewGuid()}")
            .Options);

    private static async Task<(ExpedienteDetailService Sut, int ExpedienteId)> SeedAsync(ApplicationDbContext ctx)
    {
        ctx.Roles.Add(new Role { IdRol = 1, NombreRol = "Admin", Activo = true });
        ctx.Usuarios.Add(new Usuario
        {
            IdUsuario = 1,
            Nombre = "Ana",
            Correo = "ana@test.com",
            PasswordHash = "hash",
            IdRol = 1,
            Activo = true,
            FechaCreacion = DateTime.Now,
        });
        ctx.EstadosExpedientes.Add(new EstadosExpediente { IdEstado = 1, NombreEstado = "Activo", OrdenProceso = 1, Activo = true });
        ctx.TiposExpediente.Add(new TipoExpediente { IdTipoExpediente = 1, Nombre = "Divorcio", Activo = true });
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
        return (new ExpedienteDetailService(new UnitOfWork(ctx), new DefaultTenantContext()), id);
    }

    [Fact]
    public async Task GetDetailAsync_OwnerCanView()
    {
        using var ctx = BuildContext();
        var (sut, id) = await SeedAsync(ctx);

        var result = await sut.GetDetailAsync(new ExpedienteDetailRequest
        {
            IdExpediente = id,
            UserId = 1,
            IsAdmin = false,
        });

        result.Error.Should().Be(ExpedienteDetailError.None);
        result.ViewModel!.Expediente.CodigoExpediente.Should().Be("EXP-2026-001");
        result.ViewModel.CanGestionar.Should().BeTrue();
    }

    [Fact]
    public async Task GetDetailAsync_OtherUserForbidden()
    {
        using var ctx = BuildContext();
        var (sut, id) = await SeedAsync(ctx);

        var result = await sut.GetDetailAsync(new ExpedienteDetailRequest
        {
            IdExpediente = id,
            UserId = 2,
            IsAdmin = false,
        });

        result.Error.Should().Be(ExpedienteDetailError.Forbidden);
    }

    [Fact]
    public async Task GetDetailAsync_AdminCanViewAny()
    {
        using var ctx = BuildContext();
        var (sut, id) = await SeedAsync(ctx);

        var result = await sut.GetDetailAsync(new ExpedienteDetailRequest
        {
            IdExpediente = id,
            UserId = 99,
            IsAdmin = true,
        });

        result.Error.Should().Be(ExpedienteDetailError.None);
    }
}
