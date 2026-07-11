using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Testing;

/// <summary>Semilla mínima para pruebas de integración (entorno Testing).</summary>
internal static class IntegrationTestSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db)
    {
        if (await db.Usuarios.AnyAsync())
        {
            return;
        }

        if (!await db.Tenants.AnyAsync())
        {
            db.Tenants.Add(new Tenant { Codigo = "default", Nombre = "Test", Activo = true });
            await db.SaveChangesAsync();
        }

        var tenantId = await db.Tenants.Select(t => t.IdTenant).FirstAsync();

        if (!await db.Roles.AnyAsync())
        {
            db.Roles.Add(new Role
            {
                NombreRol = RoleNames.Administrador,
                Descripcion = "Admin test",
                Activo = true,
            });
            await db.SaveChangesAsync();
        }

        var rolId = await db.Roles.Where(r => r.NombreRol == RoleNames.Administrador).Select(r => r.IdRol).FirstAsync();

        var usuario = new Usuario
        {
            Nombre = "Admin Test",
            Correo = "admin@test.com",
            IdRol = rolId,
            IdTenant = tenantId,
            Activo = true,
            FechaCreacion = DateTime.UtcNow,
            PasswordHash = string.Empty,
        };
        usuario.PasswordHash = new PasswordHasher<Usuario>().HashPassword(usuario, "Test#1234");
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
    }
}
