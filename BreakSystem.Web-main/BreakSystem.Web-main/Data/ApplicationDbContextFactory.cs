using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace BreakSystem.Web.Data;

/// <summary>
/// Permite que las herramientas EF (<c>dotnet ef database update</c>) carguen la cadena de conexión
/// igual que la aplicación: appsettings + User Secrets (mismo ensamblado que el .csproj).
/// </summary>
public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var basePath = ResolveProjectDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<ApplicationDbContextFactory>()
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "No se encontró ConnectionStrings:DefaultConnection. Configura user-secrets o appsettings.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        optionsBuilder.UseSqlServer(connectionString);
        return new ApplicationDbContext(optionsBuilder.Options);
    }

    private static string ResolveProjectDirectory()
    {
        var cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "BreakSystem.Web.csproj")))
            return cwd;

        // Si ejecutas dotnet ef desde la carpeta de la solución u otra ruta
        var dir = new DirectoryInfo(cwd);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BreakSystem.Web.csproj")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return cwd;
    }
}
