using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Expedientes;
using BreakSystem.Web.Services.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class ExpedienteQueryServiceTests
{
    private static readonly ITenantContext DisabledTenant = new DefaultTenantContext();

    private sealed class FakeTenantContext(int? tenantId) : ITenantContext
    {
        public int? TenantId { get; } = tenantId;
        public bool IsMultiTenantEnabled => true;
    }
    private static ApplicationDbContext BuildContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"expquery-{Guid.NewGuid()}")
            .Options);

    private static Expediente NewExpediente(int creador, string codigo, int estado = 1, string? desc = null, DateTime? fecha = null) => new()
    {
        CodigoExpediente = codigo,
        Descripcion = desc,
        IdUsuarioCreador = creador,
        IdEstado = estado,
        IdTipoExpediente = 1,
        FechaRegistro = fecha ?? DateTime.Now,
        Activo = true,
    };

    private static async Task<ExpedienteQueryService> SeedAsync(ApplicationDbContext ctx, params Expediente[] items)
    {
        // IdEstadoNavigation y TipoExpediente son relaciones requeridas (sus FK son int no
        // anulables → INNER JOIN al hacer Include): hay que sembrar los principales referenciados
        // o las filas se descartarían en la consulta.
        foreach (var estadoId in items.Select(e => e.IdEstado).Distinct())
        {
            ctx.EstadosExpedientes.Add(new EstadosExpediente
            {
                IdEstado = estadoId,
                NombreEstado = $"Estado {estadoId}",
                OrdenProceso = estadoId,
                Activo = true,
            });
        }

        foreach (var tipoId in items.Select(e => e.IdTipoExpediente).Distinct())
        {
            ctx.TiposExpediente.Add(new TipoExpediente
            {
                IdTipoExpediente = tipoId,
                Nombre = $"Tipo {tipoId}",
                Activo = true,
            });
        }

        ctx.Expedientes.AddRange(items);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();
        return new ExpedienteQueryService(new UnitOfWork(ctx), DisabledTenant);
    }

    [Fact]
    public async Task NonAdmin_OnlySeesOwnExpedientes()
    {
        using var ctx = BuildContext();
        var sut = await SeedAsync(ctx,
            NewExpediente(1, "EXP-2026-001"),
            NewExpediente(2, "EXP-2026-002"));

        var result = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = false });

        result.Items.Should().ContainSingle().Which.IdUsuarioCreador.Should().Be(1);
    }

    [Fact]
    public async Task Admin_SeesAllExpedientes()
    {
        using var ctx = BuildContext();
        var sut = await SeedAsync(ctx,
            NewExpediente(1, "EXP-2026-001"),
            NewExpediente(2, "EXP-2026-002"));

        var result = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 99, IsAdmin = true });

        result.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Search_MatchesCodigoOrDescripcion()
    {
        using var ctx = BuildContext();
        var sut = await SeedAsync(ctx,
            NewExpediente(1, "EXP-2026-001", desc: "Divorcio mutuo"),
            NewExpediente(1, "EXP-2026-777", desc: "Separación"));

        var byCodigo = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true, Search = "777" });
        var byDesc = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true, Search = "mutuo" });

        byCodigo.Items.Should().ContainSingle().Which.CodigoExpediente.Should().Be("EXP-2026-777");
        byDesc.Items.Should().ContainSingle().Which.CodigoExpediente.Should().Be("EXP-2026-001");
    }

    [Fact]
    public async Task EstadoFilter_RestrictsByEstado()
    {
        using var ctx = BuildContext();
        var sut = await SeedAsync(ctx,
            NewExpediente(1, "EXP-2026-001", estado: 1),
            NewExpediente(1, "EXP-2026-002", estado: 2));

        var result = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true, EstadoId = 2 });

        result.Items.Should().ContainSingle().Which.IdEstado.Should().Be(2);
    }

    [Fact]
    public async Task Ordering_NewestFirst()
    {
        using var ctx = BuildContext();
        var sut = await SeedAsync(ctx,
            NewExpediente(1, "OLD", fecha: new DateTime(2020, 1, 1)),
            NewExpediente(1, "NEW", fecha: new DateTime(2026, 1, 1)));

        var result = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true });

        result.Items.First().CodigoExpediente.Should().Be("NEW");
    }

    [Fact]
    public async Task GetForExport_AppliesFiltersWithoutPaging()
    {
        using var ctx = BuildContext();
        var items = Enumerable.Range(1, 30)
            .Select(i => NewExpediente(1, $"EXP-{i:000}"))
            .ToArray();
        var sut = await SeedAsync(ctx, items);

        var exported = await sut.GetForExportAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true });

        exported.Should().HaveCount(30);
    }

    [Fact]
    public async Task GetForExport_NonAdmin_OnlyOwn()
    {
        using var ctx = BuildContext();
        var sut = await SeedAsync(ctx,
            NewExpediente(1, "EXP-2026-001"),
            NewExpediente(2, "EXP-2026-002"));

        var exported = await sut.GetForExportAsync(new ExpedienteListFilter { UserId = 2, IsAdmin = false });

        exported.Should().ContainSingle().Which.IdUsuarioCreador.Should().Be(2);
    }

    [Fact]
    public async Task Pagination_RespectsPageSize()
    {
        using var ctx = BuildContext();
        var items = Enumerable.Range(1, 25)
            .Select(i => NewExpediente(1, $"EXP-{i:000}"))
            .ToArray();
        var sut = await SeedAsync(ctx, items);

        var page1 = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true, Page = 1, PageSize = 10 });

        page1.Items.Should().HaveCount(10);
        page1.TotalCount.Should().Be(25);
        page1.TotalPages.Should().Be(3);
    }

    [Fact]
    public async Task MultiTenant_FiltersByTenantId()
    {
        using var ctx = BuildContext();
        ctx.Tenants.AddRange(
            new Tenant { IdTenant = 1, Codigo = "a", Nombre = "A", Activo = true },
            new Tenant { IdTenant = 2, Codigo = "b", Nombre = "B", Activo = true });
        await ctx.SaveChangesAsync();

        var exp1 = NewExpediente(1, "EXP-T1");
        exp1.IdTenant = 1;
        var exp2 = NewExpediente(1, "EXP-T2");
        exp2.IdTenant = 2;

        var uow = new UnitOfWork(ctx);
        foreach (var estadoId in new[] { 1 })
        {
            ctx.EstadosExpedientes.Add(new EstadosExpediente
            {
                IdEstado = estadoId,
                NombreEstado = $"Estado {estadoId}",
                OrdenProceso = estadoId,
                Activo = true,
            });
        }
        ctx.TiposExpediente.Add(new TipoExpediente { IdTipoExpediente = 1, Nombre = "Tipo", Activo = true });
        ctx.Expedientes.AddRange(exp1, exp2);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var sut = new ExpedienteQueryService(uow, new FakeTenantContext(1));
        var result = await sut.GetPagedAsync(new ExpedienteListFilter { UserId = 1, IsAdmin = true });

        result.Items.Should().ContainSingle().Which.CodigoExpediente.Should().Be("EXP-T1");
    }
}
