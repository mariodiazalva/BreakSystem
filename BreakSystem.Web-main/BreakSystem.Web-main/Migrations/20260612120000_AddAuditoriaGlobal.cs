using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations;

/// <inheritdoc />
public partial class AddAuditoriaGlobal : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'[dbo].[AuditoriaGlobal]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[AuditoriaGlobal] (
                    [IdAuditoria] INT IDENTITY(1,1) NOT NULL,
                    [IdUsuario] INT NULL,
                    [IdExpediente] INT NULL,
                    [Modulo] VARCHAR(50) NOT NULL,
                    [Accion] VARCHAR(200) NOT NULL,
                    [Detalle] VARCHAR(500) NULL,
                    [IpAddress] VARCHAR(45) NULL,
                    [Fecha] DATETIME NOT NULL CONSTRAINT DF_AuditoriaGlobal_Fecha DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT [PK_AuditoriaGlobal] PRIMARY KEY ([IdAuditoria]),
                    CONSTRAINT [FK_AuditoriaGlobal_Usuarios] FOREIGN KEY ([IdUsuario]) REFERENCES [Usuarios]([IdUsuario]) ON DELETE SET NULL,
                    CONSTRAINT [FK_AuditoriaGlobal_Expedientes] FOREIGN KEY ([IdExpediente]) REFERENCES [Expedientes]([IdExpediente]) ON DELETE SET NULL
                );
                CREATE INDEX [IX_AuditoriaGlobal_Fecha] ON [dbo].[AuditoriaGlobal]([Fecha]);
                CREATE INDEX [IX_AuditoriaGlobal_Modulo] ON [dbo].[AuditoriaGlobal]([Modulo]);
            END
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AuditoriaGlobal");
    }
}
