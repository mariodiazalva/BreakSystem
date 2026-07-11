using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations;

public partial class AddExpedienteClienteAndRecordatorios : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF COL_LENGTH('dbo.Expedientes', 'IdUsuarioCliente') IS NULL
            BEGIN
                ALTER TABLE [Expedientes] ADD [IdUsuarioCliente] INT NULL;
                CREATE NONCLUSTERED INDEX [IX_Expedientes_IdUsuarioCliente] ON [Expedientes]([IdUsuarioCliente]);
            END

            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Expedientes_UsuariosCliente')
            BEGIN
                ALTER TABLE [Expedientes] ADD CONSTRAINT [FK_Expedientes_UsuariosCliente]
                    FOREIGN KEY ([IdUsuarioCliente]) REFERENCES [Usuarios]([IdUsuario]) ON DELETE SET NULL;
            END

            IF OBJECT_ID(N'[dbo].[RecordatoriosEmail]', N'U') IS NULL
            BEGIN
                CREATE TABLE [RecordatoriosEmail] (
                    [IdRecordatorio] INT IDENTITY(1,1) NOT NULL,
                    [Clave] VARCHAR(120) NOT NULL,
                    [EnviadoUtc] DATETIME2 NOT NULL,
                    CONSTRAINT [PK_RecordatoriosEmail] PRIMARY KEY ([IdRecordatorio]),
                    CONSTRAINT [UQ_RecordatoriosEmail_Clave] UNIQUE ([Clave])
                );
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "RecordatoriosEmail");
        migrationBuilder.DropForeignKey(name: "FK_Expedientes_UsuariosCliente", table: "Expedientes");
        migrationBuilder.DropIndex(name: "IX_Expedientes_IdUsuarioCliente", table: "Expedientes");
        migrationBuilder.DropColumn(name: "IdUsuarioCliente", table: "Expedientes");
    }
}
