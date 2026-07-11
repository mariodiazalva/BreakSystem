using System.Linq.Expressions;
using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services;

/// <summary>
/// Encapsula migraciones, ajustes de esquema legacy y semillas de catálogos
/// para que <c>Program.cs</c> quede limpio y la inicialización sea testable.
/// </summary>
public class DatabaseInitializer
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<DatabaseInitializer> _logger;
    private readonly DemoDataSeeder _demoSeeder;

    private static readonly string[] TiposExpedienteSeed =
    {
        "Divorcio rápido",
        "Divorcio notarial",
        "Divorcio judicial",
        "Separación convencional",
        "Tenencia y alimentos",
        "Liquidación de bienes",
        "Régimen de visitas",
        "Pensión alimenticia",
        "Custodia de menores",
        "Violencia familiar",
        "Otros"
    };

    private static readonly (string Nombre, bool EsObligatorio)[] TiposDocumentoSeed =
    {
        ("Solicitud", true),
        ("Acta de matrimonio", true),
        ("DNI de cónyuges", true),
        ("Declaración jurada", true),
        ("Comprobante de pago", true),
        ("Partida de nacimiento", false),
        ("Convenio de alimentos", false),
        ("Convenio de tenencia", false),
        ("Demanda de divorcio", false),
        ("Resolución judicial", false),
        ("Poder notarial", false),
        ("Constancia domiciliaria", false),
        ("Otros", false),
    };

    private static readonly (string Nombre, int Orden)[] EstadosSeed =
    {
        ("Activo", 1),
        ("En proceso", 2),
        ("Cerrado", 3),
        ("Archivado", 4),
    };

    public DatabaseInitializer(
        ApplicationDbContext db,
        IConfiguration config,
        ILogger<DatabaseInitializer> logger,
        DemoDataSeeder demoSeeder)
    {
        _db = db;
        _config = config;
        _logger = logger;
        _demoSeeder = demoSeeder;
    }

    public async Task InitializeAsync()
    {
        await ApplyMigrationsAsync();

        if (!await _db.Database.CanConnectAsync())
        {
            _logger.LogWarning("La base de datos no es accesible. Se omiten semillas iniciales.");
            return;
        }

        await UpgradeLegacySchemaAsync();
        await SeedDefaultTenantAsync();
        await SeedRolesAsync();
        await SeedAdminUserAsync();
        await SeedCatalogsAsync();
        await SeedDemoDataAsync();
    }

    private async Task SeedDemoDataAsync()
    {
        try
        {
            await _demoSeeder.SeedAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Semilla de datos de demostración omitida.");
        }
    }

    private async Task ApplyMigrationsAsync()
    {
        try
        {
            await _db.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No se pudieron aplicar migraciones pendientes (Update-Database). " +
                "Revise SQL Server y la cadena de conexión.");
        }
    }

    private async Task UpgradeLegacySchemaAsync()
    {
        // Ajusta columnas de DocumentosPendientesAprobacion en bases legacy.
        // Si el usuario de BD no tiene permisos DDL, se ignora silenciosamente.
        const string sql = """
            IF OBJECT_ID(N'[dbo].[DocumentosPendientesAprobacion]', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'FechaEnvio') IS NOT NULL
                   AND COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'FechaSubida') IS NULL
                BEGIN
                    EXEC sp_rename 'dbo.DocumentosPendientesAprobacion.FechaEnvio', 'FechaSubida', 'COLUMN';
                END

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'Observacion') IS NOT NULL
                   AND COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'ObservacionesUsuario') IS NULL
                BEGIN
                    EXEC sp_rename 'dbo.DocumentosPendientesAprobacion.Observacion', 'ObservacionesUsuario', 'COLUMN';
                END

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'ObservacionesInternas') IS NULL
                    ALTER TABLE dbo.DocumentosPendientesAprobacion ADD ObservacionesInternas VARCHAR(800) NULL;

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NULL
                    ALTER TABLE dbo.DocumentosPendientesAprobacion ADD IdTipoExpediente INT NULL;

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NULL
                    ALTER TABLE dbo.DocumentosPendientesAprobacion ADD NumeroExpediente VARCHAR(50) NULL;

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NULL
                    ALTER TABLE dbo.DocumentosPendientesAprobacion ADD UrlArchivo VARCHAR(255) NULL;

                UPDATE dbo.DocumentosPendientesAprobacion
                SET UrlArchivo = ISNULL(UrlArchivo, '')
                WHERE UrlArchivo IS NULL;

                UPDATE dbo.DocumentosPendientesAprobacion
                SET NumeroExpediente = ISNULL(NumeroExpediente, 'N/D')
                WHERE NumeroExpediente IS NULL;

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NOT NULL
                    ALTER TABLE dbo.DocumentosPendientesAprobacion ALTER COLUMN UrlArchivo VARCHAR(255) NOT NULL;

                IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NOT NULL
                    ALTER TABLE dbo.DocumentosPendientesAprobacion ALTER COLUMN NumeroExpediente VARCHAR(50) NOT NULL;
            END

            IF OBJECT_ID(N'[dbo].[EventosCalendario]', N'U') IS NOT NULL
               AND COL_LENGTH('dbo.EventosCalendario', 'Color') IS NULL
            BEGIN
                ALTER TABLE dbo.EventosCalendario
                    ADD Color VARCHAR(7) NOT NULL
                        CONSTRAINT DF_EventosCalendario_Color DEFAULT '#7c3aed';
            END

            IF OBJECT_ID(N'[dbo].[Expedientes]', N'U') IS NOT NULL
               AND COL_LENGTH('dbo.Expedientes', 'FechaMatrimonio') IS NULL
            BEGIN
                ALTER TABLE dbo.Expedientes ADD FechaMatrimonio DATE NULL;
            END

            IF OBJECT_ID(N'[dbo].[AuditoriaGlobal]', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.AuditoriaGlobal (
                    IdAuditoria INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    IdUsuario INT NULL,
                    IdExpediente INT NULL,
                    Modulo VARCHAR(50) NOT NULL,
                    Accion VARCHAR(200) NOT NULL,
                    Detalle VARCHAR(500) NULL,
                    IpAddress VARCHAR(45) NULL,
                    Fecha DATETIME NOT NULL CONSTRAINT DF_AuditoriaGlobal_Fecha DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT FK_AuditoriaGlobal_Usuarios FOREIGN KEY (IdUsuario) REFERENCES Usuarios(IdUsuario) ON DELETE SET NULL,
                    CONSTRAINT FK_AuditoriaGlobal_Expedientes FOREIGN KEY (IdExpediente) REFERENCES Expedientes(IdExpediente) ON DELETE SET NULL
                );
                CREATE INDEX IX_AuditoriaGlobal_Fecha ON dbo.AuditoriaGlobal(Fecha);
                CREATE INDEX IX_AuditoriaGlobal_Modulo ON dbo.AuditoriaGlobal(Modulo);
            END

            IF OBJECT_ID(N'[dbo].[Expedientes]', N'U') IS NOT NULL
               AND COL_LENGTH('dbo.Expedientes', 'IdUsuarioCliente') IS NULL
            BEGIN
                ALTER TABLE dbo.Expedientes ADD IdUsuarioCliente INT NULL;
                CREATE NONCLUSTERED INDEX IX_Expedientes_IdUsuarioCliente ON dbo.Expedientes(IdUsuarioCliente);
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Expedientes_UsuariosCliente')
                    ALTER TABLE dbo.Expedientes ADD CONSTRAINT FK_Expedientes_UsuariosCliente
                        FOREIGN KEY (IdUsuarioCliente) REFERENCES Usuarios(IdUsuario) ON DELETE SET NULL;
            END

            IF OBJECT_ID(N'[dbo].[RecordatoriosEmail]', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.RecordatoriosEmail (
                    IdRecordatorio INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    Clave VARCHAR(120) NOT NULL,
                    EnviadoUtc DATETIME2 NOT NULL,
                    CONSTRAINT UQ_RecordatoriosEmail_Clave UNIQUE (Clave)
                );
            END

            IF OBJECT_ID(N'[dbo].[Tenants]', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Tenants (
                    IdTenant INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    Codigo VARCHAR(30) NOT NULL,
                    Nombre VARCHAR(100) NOT NULL,
                    Activo BIT NOT NULL CONSTRAINT DF_Tenants_Activo DEFAULT 1,
                    CONSTRAINT UQ_Tenants_Codigo UNIQUE (Codigo)
                );
                SET IDENTITY_INSERT dbo.Tenants ON;
                INSERT INTO dbo.Tenants (IdTenant, Codigo, Nombre, Activo)
                VALUES (1, 'default', 'Despacho principal', 1);
                SET IDENTITY_INSERT dbo.Tenants OFF;
            END

            IF OBJECT_ID(N'[dbo].[Usuarios]', N'U') IS NOT NULL
               AND COL_LENGTH('dbo.Usuarios', 'IdTenant') IS NULL
            BEGIN
                ALTER TABLE dbo.Usuarios ADD IdTenant INT NOT NULL CONSTRAINT DF_Usuarios_IdTenant DEFAULT 1;
                CREATE NONCLUSTERED INDEX IX_Usuarios_IdTenant ON dbo.Usuarios(IdTenant);
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Usuarios_Tenants')
                    ALTER TABLE dbo.Usuarios ADD CONSTRAINT FK_Usuarios_Tenants
                        FOREIGN KEY (IdTenant) REFERENCES Tenants(IdTenant);
            END

            IF OBJECT_ID(N'[dbo].[Expedientes]', N'U') IS NOT NULL
               AND COL_LENGTH('dbo.Expedientes', 'IdTenant') IS NULL
            BEGIN
                ALTER TABLE dbo.Expedientes ADD IdTenant INT NOT NULL CONSTRAINT DF_Expedientes_IdTenant DEFAULT 1;
                CREATE NONCLUSTERED INDEX IX_Expedientes_IdTenant ON dbo.Expedientes(IdTenant);
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Expedientes_Tenants')
                    ALTER TABLE dbo.Expedientes ADD CONSTRAINT FK_Expedientes_Tenants
                        FOREIGN KEY (IdTenant) REFERENCES Tenants(IdTenant);
            END
            """;

        try
        {
            await _db.Database.ExecuteSqlRawAsync(sql);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Upgrade de esquema legacy omitido (permisos o esquema distinto).");
        }
    }

    private async Task SeedDefaultTenantAsync()
    {
        try
        {
            if (await _db.Tenants.AnyAsync())
            {
                return;
            }

            _db.Tenants.Add(new Tenant
            {
                Codigo = "default",
                Nombre = "Despacho principal",
                Activo = true,
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Semilla de tenant por defecto omitida.");
        }
    }

    private async Task SeedRolesAsync()
    {
        try
        {
            var existing = await _db.Roles
                .Select(r => r.NombreRol)
                .ToListAsync();

            var rolesToCreate = new (string Nombre, string Descripcion)[]
            {
                (RoleNames.Administrador, "Acceso total al sistema y gestión de usuarios"),
                (RoleNames.Asistente,     "Carga y seguimiento de documentos / expedientes"),
                (RoleNames.Cliente,       "Consulta de expedientes asignados y envío de documentos"),
            };

            foreach (var (nombre, descripcion) in rolesToCreate)
            {
                if (!existing.Contains(nombre))
                {
                    _db.Roles.Add(new Role
                    {
                        NombreRol = nombre,
                        Descripcion = descripcion,
                        Activo = true
                    });
                }
            }

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudieron sembrar los roles base.");
        }
    }

    /// <summary>
    /// Crea un usuario administrador inicial si no existe ninguno con rol Administrador.
    /// Las credenciales se leen de configuración (user-secrets / appsettings):
    ///   "AdminSeed:Email"    (default admin@local)
    ///   "AdminSeed:Password" (default Admin#2026 — cambiar tras el primer login)
    ///   "AdminSeed:Nombre"   (default Administrador)
    /// </summary>
    private async Task SeedAdminUserAsync()
    {
        try
        {
            var rolAdmin = await _db.Roles.FirstOrDefaultAsync(r => r.NombreRol == RoleNames.Administrador);
            if (rolAdmin is null) return;

            var existeAlgunoAdmin = await _db.Usuarios
                .AnyAsync(u => u.IdRol == rolAdmin.IdRol && u.Activo);
            if (existeAlgunoAdmin) return;

            var email = (_config["AdminSeed:Email"] ?? "admin@local").Trim().ToLowerInvariant();
            var password = _config["AdminSeed:Password"] ?? "Admin#2026";
            var nombre = _config["AdminSeed:Nombre"] ?? "Administrador";

            var existing = await _db.Usuarios.FirstOrDefaultAsync(u => u.Correo == email);
            if (existing is not null)
            {
                existing.IdRol = rolAdmin.IdRol;
                existing.Activo = true;
            }
            else
            {
                var nuevo = new Usuario
                {
                    Nombre = nombre,
                    Correo = email,
                    IdRol = rolAdmin.IdRol,
                    IdTenant = 1,
                    Activo = true,
                    FechaCreacion = DateTime.Now,
                    PasswordHash = string.Empty
                };
                nuevo.PasswordHash = new PasswordHasher<Usuario>().HashPassword(nuevo, password);
                _db.Usuarios.Add(nuevo);
            }

            await _db.SaveChangesAsync();
            _logger.LogInformation(
                "Usuario administrador inicial asegurado ({Email}). Cambie la contraseña tras el primer ingreso.",
                email);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo sembrar el usuario administrador inicial.");
        }
    }

    private async Task SeedCatalogsAsync()
    {
        await SeedIfMissingAsync<TipoExpediente>(_db.TiposExpediente, t => t.Nombre, TiposExpedienteSeed,
            n => new TipoExpediente { Nombre = n, Activo = true }, "TiposExpediente");

        await SeedTiposDocumentoAsync();

        try
        {
            var existentes = await _db.EstadosExpedientes
                .Select(e => e.NombreEstado)
                .ToListAsync();

            foreach (var (nombre, orden) in EstadosSeed)
            {
                if (!existentes.Contains(nombre))
                {
                    _db.EstadosExpedientes.Add(new EstadosExpediente
                    {
                        NombreEstado = nombre,
                        OrdenProceso = orden,
                        Activo = true
                    });
                }
            }
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Semilla de EstadosExpedientes omitida.");
        }

        await SeedTiposPagoAsync();
    }

    private async Task SeedTiposDocumentoAsync()
    {
        try
        {
            var existentes = await _db.TiposDocumentos.ToListAsync();
            var porNombre = existentes.ToDictionary(t => t.Nombre, StringComparer.OrdinalIgnoreCase);

            foreach (var (nombre, esObligatorio) in TiposDocumentoSeed)
            {
                if (porNombre.TryGetValue(nombre, out var actual))
                {
                    if (esObligatorio && !actual.EsObligatorio)
                    {
                        actual.EsObligatorio = true;
                    }

                    continue;
                }

                _db.TiposDocumentos.Add(new TiposDocumento
                {
                    Nombre = nombre,
                    Activo = true,
                    EsObligatorio = esObligatorio,
                });
            }

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Semilla de TiposDocumento omitida.");
        }
    }

    private async Task SeedTiposPagoAsync()
    {
        try
        {
            var catalogo = new (string Nombre, bool EsUnico)[]
            {
                ("Tasa judicial", true),
                ("Honorarios profesionales", true),
                ("Arancel notarial", true),
                ("Gastos procesales / copias", true),
                ("Otros", false),
            };

            var existentes = await _db.TiposPagos.Select(t => t.Nombre).ToListAsync();
            var setExist = existentes.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var (nombre, esUnico) in catalogo)
            {
                if (setExist.Contains(nombre))
                {
                    continue;
                }

                _db.TiposPagos.Add(new TiposPago
                {
                    Nombre = nombre,
                    EsUnicoPorExpediente = esUnico
                });
                setExist.Add(nombre);
            }

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Semilla de TiposPago omitida.");
        }
    }

    private async Task SeedIfMissingAsync<TEntity>(
        DbSet<TEntity> set,
        Expression<Func<TEntity, string>> selector,
        IEnumerable<string> candidatos,
        Func<string, TEntity> factory,
        string contextoLog) where TEntity : class
    {
        try
        {
            var existentes = (await set.Select(selector).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var nuevos = candidatos
                .Where(n => !existentes.Contains(n))
                .Select(factory)
                .ToList();

            if (nuevos.Count > 0)
            {
                set.AddRange(nuevos);
                await _db.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Semilla de {Catalogo} omitida.", contextoLog);
        }
    }
}
