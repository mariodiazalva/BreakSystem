using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations;

public partial class AddMultiTenant : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'[dbo].[Tenants]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Tenants] (
                    [IdTenant] INT IDENTITY(1,1) NOT NULL,
                    [Codigo] VARCHAR(30) NOT NULL,
                    [Nombre] VARCHAR(100) NOT NULL,
                    [Activo] BIT NOT NULL CONSTRAINT DF_Tenants_Activo DEFAULT 1,
                    CONSTRAINT [PK_Tenants] PRIMARY KEY ([IdTenant]),
                    CONSTRAINT [UQ_Tenants_Codigo] UNIQUE ([Codigo])
                );

                SET IDENTITY_INSERT [Tenants] ON;
                INSERT INTO [Tenants] ([IdTenant], [Codigo], [Nombre], [Activo])
                VALUES (1, N'default', N'Despacho principal', 1);
                SET IDENTITY_INSERT [Tenants] OFF;
            END

            IF COL_LENGTH('dbo.Usuarios', 'IdTenant') IS NULL
            BEGIN
                ALTER TABLE [Usuarios] ADD [IdTenant] INT NOT NULL CONSTRAINT DF_Usuarios_IdTenant DEFAULT 1;
                CREATE NONCLUSTERED INDEX [IX_Usuarios_IdTenant] ON [Usuarios]([IdTenant]);
            END

            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Usuarios_Tenants')
            BEGIN
                ALTER TABLE [Usuarios] ADD CONSTRAINT [FK_Usuarios_Tenants]
                    FOREIGN KEY ([IdTenant]) REFERENCES [Tenants]([IdTenant]);
            END

            IF COL_LENGTH('dbo.Expedientes', 'IdTenant') IS NULL
            BEGIN
                ALTER TABLE [Expedientes] ADD [IdTenant] INT NOT NULL CONSTRAINT DF_Expedientes_IdTenant DEFAULT 1;
                CREATE NONCLUSTERED INDEX [IX_Expedientes_IdTenant] ON [Expedientes]([IdTenant]);
            END

            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Expedientes_Tenants')
            BEGIN
                ALTER TABLE [Expedientes] ADD CONSTRAINT [FK_Expedientes_Tenants]
                    FOREIGN KEY ([IdTenant]) REFERENCES [Tenants]([IdTenant]);
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Expedientes_Tenants", table: "Expedientes");
        migrationBuilder.DropForeignKey(name: "FK_Usuarios_Tenants", table: "Usuarios");
        migrationBuilder.DropIndex(name: "IX_Expedientes_IdTenant", table: "Expedientes");
        migrationBuilder.DropIndex(name: "IX_Usuarios_IdTenant", table: "Usuarios");
        migrationBuilder.DropColumn(name: "IdTenant", table: "Expedientes");
        migrationBuilder.DropColumn(name: "IdTenant", table: "Usuarios");
        migrationBuilder.DropTable(name: "Tenants");
    }
}
